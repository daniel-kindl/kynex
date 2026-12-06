using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// Keeps the update state in its own SQLite file, apart from the workout store. The file holds one row. A trigger refuses
/// a save that lowers a trusted manifest or ledger sequence, so that a fault in the checker cannot weaken the
/// anti-rollback rules. The file holds only public release metadata and timing data. It holds no workout data.
/// </summary>
public sealed class SqliteUpdateStateStore : IUpdateStateStore
{
    private const int SCHEMA_VERSION = 2;
    private const int BUSY_TIMEOUT_SECONDS = 30;

    private const string SCHEMA =
        "CREATE TABLE update_state ( " +
        "id INTEGER PRIMARY KEY CHECK (id = 1), " +
        "trusted_manifest_sequence INTEGER CHECK (trusted_manifest_sequence >= 1), " +
        "trusted_manifest_version TEXT, " +
        "trusted_manifest_digest TEXT, " +
        "trusted_ledger BLOB, " +
        "trusted_ledger_sequence INTEGER CHECK (trusted_ledger_sequence >= 1), " +
        "live_ledger BLOB, " +
        "live_ledger_etag TEXT, " +
        "release_list_etag TEXT, " +
        "release_list BLOB, " +
        "candidate_manifest BLOB, " +
        "candidate_signature BLOB, " +
        "last_completed_check INTEGER, " +
        "next_attempt_at INTEGER, " +
        "rate_limited_until INTEGER, " +
        "failure_count INTEGER NOT NULL CHECK (failure_count >= 0), " +
        "CHECK ((trusted_manifest_sequence IS NULL) = (trusted_manifest_version IS NULL)), " +
        "CHECK ((trusted_manifest_sequence IS NULL) = (trusted_manifest_digest IS NULL)), " +
        "CHECK ((release_list_etag IS NULL) = (release_list IS NULL)), " +
        "CHECK ((candidate_manifest IS NULL) = (candidate_signature IS NULL)) " +
        ") STRICT; " +
        "CREATE TRIGGER update_state_no_rollback BEFORE UPDATE ON update_state " +
        "WHEN (OLD.trusted_manifest_sequence IS NOT NULL " +
        "AND (NEW.trusted_manifest_sequence IS NULL OR NEW.trusted_manifest_sequence < OLD.trusted_manifest_sequence)) " +
        "OR (OLD.trusted_ledger_sequence IS NOT NULL " +
        "AND (NEW.trusted_ledger_sequence IS NULL OR NEW.trusted_ledger_sequence < OLD.trusted_ledger_sequence)) " +
        "BEGIN " +
        "SELECT RAISE(ABORT, 'trusted sequence rollback'); " +
        "END; " +
        "PRAGMA user_version = 1; ";

    private const string STEP_2 =
        "ALTER TABLE update_state ADD COLUMN candidate_notes TEXT; " +
        "PRAGMA user_version = 2; ";

    private const string SELECT =
        "SELECT trusted_manifest_sequence, trusted_manifest_version, trusted_manifest_digest, trusted_ledger, " +
        "trusted_ledger_sequence, live_ledger, live_ledger_etag, release_list_etag, release_list, " +
        "candidate_manifest, candidate_signature, last_completed_check, next_attempt_at, rate_limited_until, failure_count, " +
        "candidate_notes FROM update_state WHERE id = 1; ";

    private const string UPSERT =
        "INSERT INTO update_state (id, trusted_manifest_sequence, trusted_manifest_version, trusted_manifest_digest, " +
        "trusted_ledger, trusted_ledger_sequence, live_ledger, live_ledger_etag, release_list_etag, release_list, " +
        "candidate_manifest, candidate_signature, last_completed_check, next_attempt_at, rate_limited_until, failure_count, " +
        "candidate_notes) " +
        "VALUES (1, $manifestSequence, $manifestVersion, $manifestDigest, $ledger, $ledgerSequence, $liveLedger, $liveTag, " +
        "$listTag, $list, $candidateManifest, $candidateSignature, $lastCheck, $nextAttempt, $rateLimit, $failures, $candidateNotes) " +
        "ON CONFLICT (id) DO UPDATE SET " +
        "trusted_manifest_sequence = excluded.trusted_manifest_sequence, " +
        "trusted_manifest_version = excluded.trusted_manifest_version, " +
        "trusted_manifest_digest = excluded.trusted_manifest_digest, " +
        "trusted_ledger = excluded.trusted_ledger, " +
        "trusted_ledger_sequence = excluded.trusted_ledger_sequence, " +
        "live_ledger = excluded.live_ledger, " +
        "live_ledger_etag = excluded.live_ledger_etag, " +
        "release_list_etag = excluded.release_list_etag, " +
        "release_list = excluded.release_list, " +
        "candidate_manifest = excluded.candidate_manifest, " +
        "candidate_signature = excluded.candidate_signature, " +
        "last_completed_check = excluded.last_completed_check, " +
        "next_attempt_at = excluded.next_attempt_at, " +
        "rate_limited_until = excluded.rate_limited_until, " +
        "failure_count = excluded.failure_count, " +
        "candidate_notes = excluded.candidate_notes; ";

    private readonly string _connectionString;

    private SqliteUpdateStateStore(string connectionString)
    {
        _connectionString = connectionString;
    }

    /// <summary>Opens the store and creates its schema when the file is new.</summary>
    /// <param name="databasePath">The path of the update state file. Use a file apart from the workout store.</param>
    /// <returns>The open store.</returns>
    /// <exception cref="UpdateStateException">SQLite cannot use the file, or a newer build wrote it. The file did not change.</exception>
    public static SqliteUpdateStateStore Open(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        string connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            DefaultTimeout = BUSY_TIMEOUT_SECONDS,
        }.ToString();
        SqliteUpdateStateStore store = new(connectionString);

        // The schema steps use a connection outside the pool. A pooled connection keeps the schema that it read before,
        // and SQLite checks an ALTER TABLE against that schema when it prepares the statement, so a step could fail on a
        // file that another connection changed.
        string migrationString = new SqliteConnectionStringBuilder(connectionString) { Pooling = false }.ToString();
        try
        {
            using SqliteConnection connection = OpenConnection(migrationString);
            using SqliteTransaction transaction = connection.BeginTransaction();
            long version = ReadSchemaVersion(connection, transaction);
            if (version > SCHEMA_VERSION)
            {
                throw new UpdateStateException(string.Create(CultureInfo.InvariantCulture, $"The update state file has schema version {version}. This build reads version {SCHEMA_VERSION}."));
            }

            if (version < 1)
            {
                CreateSchema(connection, transaction);
            }

            if (version < 2)
            {
                AddCandidateNotes(connection, transaction);
            }

            transaction.Commit();
            return store;
        }
        catch (SqliteException exception)
        {
            throw new UpdateStateException("The update state file cannot be opened.", exception);
        }
    }

    /// <inheritdoc/>
    public Task<UpdateState> LoadAsync(CancellationToken cancellationToken)
    {
        return Task.Run(ReadState, cancellationToken);
    }

    /// <inheritdoc/>
    public Task SaveAsync(UpdateState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        return Task.Run(() => WriteState(state), cancellationToken);
    }

    private static long ReadSchemaVersion(SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static void CreateSchema(SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SCHEMA;
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Runs schema step 2: the release notes of the cached candidate.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The transaction of the open.</param>
    private static void AddCandidateNotes(SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = STEP_2;
        _ = command.ExecuteNonQuery();
    }

    private static UpdateState ReadRow(SqliteDataReader reader)
    {
        return new UpdateState
        {
            TrustedManifest = reader.IsDBNull(0) ? null : new TrustedManifest(reader.GetInt64(0), Version(reader.GetString(1)), reader.GetString(2)),
            TrustedLedger = Bytes(reader, 3),
            TrustedLedgerSequence = reader.IsDBNull(4) ? null : reader.GetInt64(4),
            LiveLedger = Bytes(reader, 5),
            LiveLedgerEntityTag = reader.IsDBNull(6) ? null : reader.GetString(6),
            ReleaseList = reader.IsDBNull(7) ? null : new ReleaseListCache(reader.GetString(7), Bytes(reader, 8)),
            Candidate = reader.IsDBNull(9) ? null : new CachedCandidate(Bytes(reader, 9), Bytes(reader, 10)) { Notes = reader.IsDBNull(15) ? string.Empty : reader.GetString(15) },
            LastCompletedCheck = Instant(reader, 11),
            NextAttemptAt = Instant(reader, 12),
            RateLimitedUntil = Instant(reader, 13),
            FailureCount = reader.GetInt32(14),
        };
    }

    private static ReleaseVersion Version(string text)
    {
        return ReleaseVersion.Parse(text) ?? throw new InvalidDataException("The stored trusted version is not a release version.");
    }

    private static byte[] Bytes(SqliteDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal) ? [] : (byte[])reader.GetValue(ordinal);
    }

    private static DateTimeOffset? Instant(SqliteDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal) ? null : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(ordinal));
    }

    private static void Bind(SqliteCommand command, string name, object? value)
    {
        _ = command.Parameters.AddWithValue(name, value ?? DBNull.Value);
    }

    private static byte[]? Blob(ReadOnlyMemory<byte> bytes)
    {
        return bytes.IsEmpty ? null : bytes.ToArray();
    }

    private UpdateState ReadState()
    {
        try
        {
            using SqliteConnection connection = OpenConnection(_connectionString);
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = SELECT;
            using SqliteDataReader reader = command.ExecuteReader();
            return reader.Read() ? ReadRow(reader) : UpdateState.Empty;
        }
        catch (SqliteException exception)
        {
            throw new UpdateStateException("The update state cannot be read.", exception);
        }
        catch (Exception exception) when (exception is InvalidDataException or InvalidCastException or ArgumentException or FormatException or OverflowException)
        {
            throw new UpdateStateException("The update state file has data that this build cannot read.", exception);
        }
    }

    private void WriteState(UpdateState state)
    {
        try
        {
            using SqliteConnection connection = OpenConnection(_connectionString);
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = UPSERT;
            Bind(command, "$manifestSequence", state.TrustedManifest?.Sequence);
            Bind(command, "$manifestVersion", state.TrustedManifest?.Version.ToString());
            Bind(command, "$manifestDigest", state.TrustedManifest?.Digest);
            Bind(command, "$ledger", Blob(state.TrustedLedger));
            Bind(command, "$ledgerSequence", state.TrustedLedgerSequence);
            Bind(command, "$liveLedger", Blob(state.LiveLedger));
            Bind(command, "$liveTag", state.LiveLedgerEntityTag);
            Bind(command, "$listTag", state.ReleaseList?.EntityTag);
            Bind(command, "$list", state.ReleaseList is { } list ? list.Body.ToArray() : null);
            Bind(command, "$candidateManifest", state.Candidate?.Manifest.ToArray());
            Bind(command, "$candidateSignature", state.Candidate?.Signature.ToArray());
            Bind(command, "$lastCheck", state.LastCompletedCheck?.ToUnixTimeMilliseconds());
            Bind(command, "$nextAttempt", state.NextAttemptAt?.ToUnixTimeMilliseconds());
            Bind(command, "$rateLimit", state.RateLimitedUntil?.ToUnixTimeMilliseconds());
            Bind(command, "$failures", state.FailureCount);
            Bind(command, "$candidateNotes", state.Candidate?.Notes);
            _ = command.ExecuteNonQuery();
        }
        catch (SqliteException exception)
        {
            throw new UpdateStateException("The update state cannot be saved.", exception);
        }
    }

    private static SqliteConnection OpenConnection(string connectionString)
    {
        SqliteConnection connection = new(connectionString);
        try
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA synchronous = FULL;";
            _ = command.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}
