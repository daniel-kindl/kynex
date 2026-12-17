using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// The SQLite store of workout sessions. SQLite is the local authority for Kynex-owned data.
/// </summary>
public sealed class SqliteWorkoutStore : IWorkoutSessionRepository
{
    /// <summary>Writes a verified, unencrypted copy to a new file.</summary>
    /// <param name="path">Destination file.</param>
    /// <returns>True when the verified copy was saved.</returns>
    internal bool TrySnapshot(string path)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
        try
        {
            CopyInto(temporary);
            if (!VerifySnapshot(temporary))
            {
                return false;
            }

            File.Move(temporary, path);
            return true;
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    /// <summary>Copies the database into a new file while no restore runs.</summary>
    /// <param name="path">The new file.</param>
    private void CopyInto(string path)
    {
        _gate.EnterShared();
        try
        {
            using SqliteConnection source = OpenConnection();
            using SqliteCommand vacuum = source.CreateCommand();
            vacuum.CommandText = "VACUUM INTO $path;";
            _ = vacuum.Parameters.AddWithValue("$path", path);
            _ = vacuum.ExecuteNonQuery();
        }
        finally
        {
            _gate.ExitShared();
        }
    }

    private static bool VerifySnapshot(string path)
    {
        using SqliteConnection copy = new(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        copy.Open();
        using SqliteCommand integrity = copy.CreateCommand();
        integrity.CommandText = "PRAGMA integrity_check;";
        using SqliteCommand version = copy.CreateCommand();
        version.CommandText = "PRAGMA user_version;";
        return string.Equals(integrity.ExecuteScalar() as string, "ok", StringComparison.Ordinal) && version.ExecuteScalar() is long current && current == StoreSchema.Migrations[^1].Version;
    }

    private const string MIGRATE = "migrate";
    private const string READ = "read";

    /// <summary>The busy timeout of a store connection. It is the default of Microsoft.Data.Sqlite.</summary>
    private const int BUSY_TIMEOUT_SECONDS = 30;

    private readonly string _connectionString;
    private readonly ILogger _logger;
    private readonly StoreGate _gate;

    private SqliteWorkoutStore(string databasePath, string connectionString, ILogger logger)
    {
        DatabasePath = databasePath;
        _connectionString = connectionString;
        _logger = logger;
        _gate = StoreGate.For(databasePath);
    }

    /// <summary>Gets the path of the database file.</summary>
    internal string DatabasePath { get; }

    /// <summary>Opens the store and moves its schema to the current version.</summary>
    /// <param name="databasePath">The path of the database file. The open creates the file when it does not exist.</param>
    /// <param name="logger">The logger for terminal store failures.</param>
    /// <returns>The open store.</returns>
    /// <exception cref="StoreMigrationException">The schema could not move to the current version. The file did not change.</exception>
    public static SqliteWorkoutStore Open(string databasePath, ILogger<SqliteWorkoutStore> logger)
    {
        return Open(databasePath, logger, StoreSchema.Migrations);
    }

    /// <summary>
    /// Opens the store and moves its schema to the current version. Before the first schema step of an update, the open
    /// makes a verified recovery snapshot of the store.
    /// </summary>
    /// <param name="databasePath">The path of the database file. The open creates the file when it does not exist.</param>
    /// <param name="recovery">The recovery snapshot.</param>
    /// <param name="logger">The logger for the snapshot and the terminal store failures.</param>
    /// <returns>The open store.</returns>
    /// <exception cref="StoreMigrationException">
    /// The schema could not move to the current version. The reason tells why. No schema step ran without a verified snapshot.
    /// </exception>
    public static SqliteWorkoutStore Open(string databasePath, MigrationRecovery recovery, ILogger<SqliteWorkoutStore> logger)
    {
        ArgumentNullException.ThrowIfNull(recovery);
        return Open(databasePath, logger, StoreSchema.Migrations, recovery);
    }

    internal static SqliteWorkoutStore Open(string databasePath, ILogger logger, IReadOnlyList<StoreMigration> migrations)
    {
        return Open(databasePath, logger, migrations, BUSY_TIMEOUT_SECONDS);
    }

    internal static SqliteWorkoutStore Open(string databasePath, ILogger logger, IReadOnlyList<StoreMigration> migrations, MigrationRecovery? recovery)
    {
        return Open(databasePath, logger, migrations, BUSY_TIMEOUT_SECONDS, recovery);
    }

    /// <summary>Opens the store with a busy timeout. A test uses a short timeout to make a locked file fail fast.</summary>
    /// <param name="databasePath">The path of the database file.</param>
    /// <param name="logger">The logger for terminal store failures.</param>
    /// <param name="migrations">The schema steps, in order.</param>
    /// <param name="busyTimeoutSeconds">How long a command waits for a lock that another connection holds.</param>
    /// <returns>The open store.</returns>
    internal static SqliteWorkoutStore Open(string databasePath, ILogger logger, IReadOnlyList<StoreMigration> migrations, int busyTimeoutSeconds)
    {
        return Open(databasePath, logger, migrations, busyTimeoutSeconds, recovery: null);
    }

    /// <summary>Opens the store with a busy timeout and an optional recovery snapshot.</summary>
    /// <param name="databasePath">The path of the database file.</param>
    /// <param name="logger">The logger for terminal store failures.</param>
    /// <param name="migrations">The schema steps, in order.</param>
    /// <param name="busyTimeoutSeconds">How long a command waits for a lock that another connection holds.</param>
    /// <param name="recovery">The recovery snapshot, or null for no snapshot.</param>
    /// <returns>The open store.</returns>
    private static SqliteWorkoutStore Open(string databasePath, ILogger logger, IReadOnlyList<StoreMigration> migrations, int busyTimeoutSeconds, MigrationRecovery? recovery)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(migrations);

        string connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            DefaultTimeout = busyTimeoutSeconds,
        }.ToString();
        SqliteWorkoutStore store = new(databasePath, connectionString, logger);
        using SqliteConnection connection = store.OpenDatabase(migrations);
        if (recovery is not null)
        {
            store.PrepareRecovery(connection, migrations, recovery);
        }

        store.Migrate(connection, migrations);
        recovery?.Complete();
        return store;
    }

    /// <inheritdoc/>
    public Task<TResult> UpdateAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentNullException.ThrowIfNull(work);
        return Task.Run(() => Run(operation, deferred: false, work), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<TResult> ReadAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentNullException.ThrowIfNull(work);
        return Task.Run(() => Run(operation, deferred: true, work), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<WorkoutSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return Task.Run(() => Run(READ, deferred: true, unit => unit.Find(sessionId)), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<WorkoutSession?> FindOpenAsync(CancellationToken cancellationToken)
    {
        return Task.Run(() => Run(READ, deferred: true, static unit => unit.FindOpen()), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<Routine?> FindRoutineAsync(Guid routineId, CancellationToken cancellationToken)
    {
        return Task.Run(() => Run(READ, deferred: true, unit => unit.FindRoutine(routineId)), cancellationToken);
    }

    /// <summary>Opens the database file and sets write-ahead logging. A file that SQLite cannot use is a migration failure.</summary>
    /// <param name="migrations">The schema steps, for the target version in the failure.</param>
    /// <returns>The open connection.</returns>
    /// <exception cref="StoreMigrationException">SQLite cannot open or use the file. The file did not change.</exception>
    private SqliteConnection OpenDatabase(IReadOnlyList<StoreMigration> migrations)
    {
        try
        {
            SqliteConnection connection = OpenConnection();
            try
            {
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "PRAGMA journal_mode = WAL;";
                _ = command.ExecuteNonQuery();
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }
        catch (SqliteException exception)
        {
            StoreLog.OperationFailed(_logger, MIGRATE, StoreLog.Outcome(exception));
            throw new StoreMigrationException(StoreMigrationException.UnknownVersion, migrations.Count == 0 ? 0 : migrations[^1].Version, StoreMigrationFailure.OpenFailed, exception);
        }
    }

    /// <summary>Reads the stored schema version and makes the recovery snapshot when an update changes the schema.</summary>
    /// <param name="connection">The open connection, with no transaction.</param>
    /// <param name="migrations">The schema steps, in order.</param>
    /// <param name="recovery">The recovery snapshot.</param>
    /// <exception cref="StoreMigrationException">The version could not be read, or no verified snapshot could be made.</exception>
    private void PrepareRecovery(SqliteConnection connection, IReadOnlyList<StoreMigration> migrations, MigrationRecovery recovery)
    {
        long target = migrations.Count == 0 ? 0 : migrations[^1].Version;
        long current;
        try
        {
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version;";
            current = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }
        catch (SqliteException exception)
        {
            StoreLog.OperationFailed(_logger, MIGRATE, StoreLog.Outcome(exception));
            throw new StoreMigrationException(StoreMigrationException.UnknownVersion, target, StoreMigrationFailure.OpenFailed, exception);
        }

        recovery.Prepare(connection, DatabasePath, current, target, _logger);
    }

    /// <summary>Opens a connection. A commit returns only after SQLite wrote it durably.</summary>
    internal SqliteConnection OpenConnection()
    {
        SqliteConnection connection = new(_connectionString);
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

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "The SQL comes only from the embedded schema files, or from a test migration list. It has no user input. The version is an int, and SQLite cannot bind a parameter in a PRAGMA.")]
    private static void ExecuteSchemaStep(SqliteConnection connection, SqliteTransaction transaction, StoreMigration migration)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = migration.Sql;
        _ = command.ExecuteNonQuery();
        command.CommandText = string.Create(CultureInfo.InvariantCulture, $"PRAGMA user_version = {migration.Version};");
        _ = command.ExecuteNonQuery();
    }

    private static long ReadSchemaVersion(SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Runs work in one transaction. A write uses BEGIN IMMEDIATE, so writers run one at a time.
    /// This is the boundary that reports a terminal store failure, once.
    /// </summary>
    /// <typeparam name="TResult">The result type of the work.</typeparam>
    /// <param name="operation">The operation name for the failure report.</param>
    /// <param name="deferred">True for a read; false for a write.</param>
    /// <param name="work">The work.</param>
    /// <returns>The result of the work.</returns>
    /// <exception cref="WorkoutStoreException">
    /// SQLite failed, for example because another record owns an identifier, or the stored data cannot be read. The transaction did not commit.
    /// </exception>
    private TResult Run<TResult>(string operation, bool deferred, Func<IWorkoutSessionUnit, TResult> work)
    {
        return Run(operation, deferred, (connection, transaction) => work(new SqliteSessionUnit(connection, transaction)));
    }

    /// <summary>Runs work on the open connection in one transaction, in the background, with the failure report of the store.</summary>
    /// <typeparam name="TResult">The result type of the work.</typeparam>
    /// <param name="operation">The operation name for the failure report.</param>
    /// <param name="deferred">True for a read; false for a write.</param>
    /// <param name="work">The work.</param>
    /// <param name="cancellationToken">Cancels the start of the work.</param>
    /// <returns>The result of the work.</returns>
    /// <exception cref="WorkoutStoreException">SQLite failed, or the stored data cannot be read. The transaction did not commit.</exception>
    internal Task<TResult> RunAsync<TResult>(string operation, bool deferred, Func<SqliteConnection, SqliteTransaction, TResult> work, CancellationToken cancellationToken)
    {
        return Task.Run(() => Run(operation, deferred, work), cancellationToken);
    }

    /// <summary>Runs work on the open connection in one transaction.</summary>
    /// <typeparam name="TResult">The result type of the work.</typeparam>
    /// <param name="operation">The operation name for the failure report.</param>
    /// <param name="deferred">True for a read; false for a write.</param>
    /// <param name="work">The work.</param>
    /// <returns>The result of the work.</returns>
    /// <exception cref="WorkoutStoreException">SQLite failed, or the stored data cannot be read. The transaction did not commit.</exception>
    private TResult Run<TResult>(string operation, bool deferred, Func<SqliteConnection, SqliteTransaction, TResult> work)
    {
        _gate.EnterShared();
        try
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteTransaction transaction = connection.BeginTransaction(deferred);
            TResult result = work(connection, transaction);
            transaction.Commit();
            return result;
        }
        catch (SqliteException exception)
        {
            StoreLog.OperationFailed(_logger, operation, StoreLog.Outcome(exception));
            throw new WorkoutStoreException("The workout store could not complete the operation " + operation + ".", exception);
        }
        catch (Exception exception) when (exception is FormatException or OverflowException or InvalidDataException)
        {
            StoreLog.OperationFailed(_logger, operation, StoreLog.INVALID_STORED_DATA);
            throw new WorkoutStoreException("The workout store has data that it cannot read, in the operation " + operation + ".", exception);
        }
        finally
        {
            _gate.ExitShared();
        }
    }

    /// <summary>
    /// Runs work while no other operation on the file runs, in the background. The work opens its own connections. It must
    /// not call another operation of the store.
    /// </summary>
    /// <typeparam name="TResult">The result type of the work.</typeparam>
    /// <param name="work">The work.</param>
    /// <param name="cancellationToken">Cancels the start of the work.</param>
    /// <returns>The result of the work.</returns>
    internal Task<TResult> RunExclusiveAsync<TResult>(Func<TResult> work, CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            _gate.EnterExclusive();
            try
            {
                return work();
            }
            finally
            {
                _gate.ExitExclusive();
            }
        }, cancellationToken);
    }

    /// <summary>
    /// Runs the schema steps above the stored version. Each step reads the version and runs in one
    /// BEGIN IMMEDIATE transaction, so two opens of one file cannot run the same step.
    /// </summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="migrations">The schema steps, in order.</param>
    /// <exception cref="StoreMigrationException">
    /// A step failed, the stored version could not be read, or the stored version is newer than this build. The file keeps its version and data.
    /// The from version is unknown when the read failed.
    /// </exception>
    private void Migrate(SqliteConnection connection, IReadOnlyList<StoreMigration> migrations)
    {
        long target = migrations.Count == 0 ? 0 : migrations[^1].Version;
        while (true)
        {
            long current = StoreMigrationException.UnknownVersion;
            StoreMigration? next = null;
            try
            {
                using SqliteTransaction transaction = connection.BeginTransaction();
                current = ReadSchemaVersion(connection, transaction);
                if (current > target)
                {
                    StoreLog.OperationFailed(_logger, MIGRATE, "unsupported schema version");
                    throw new StoreMigrationException(current, target, StoreMigrationFailure.NewerSchema, innerException: null);
                }

                next = FindNextStep(migrations, current);
                if (next is null)
                {
                    return;
                }

                ExecuteSchemaStep(connection, transaction, next);
                transaction.Commit();
            }
            catch (SqliteException exception)
            {
                StoreLog.OperationFailed(_logger, MIGRATE, StoreLog.Outcome(exception));
                throw new StoreMigrationException(current, next?.Version ?? target, exception);
            }
        }
    }

    private static StoreMigration? FindNextStep(IReadOnlyList<StoreMigration> migrations, long current)
    {
        foreach (StoreMigration migration in migrations)
        {
            if (migration.Version > current)
            {
                return migration;
            }
        }

        return null;
    }
}
