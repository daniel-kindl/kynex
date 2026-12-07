using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// The recovery snapshot of the workout store before a schema change (R-050, UPD-001 step 8). When an update finds a store
/// with an older schema, the open copies the store to the recovery folder and verifies the copy before the first schema
/// step. A marker file with the target schema version stays until the last step completes. While the store is below
/// that version, a later open keeps the snapshot and makes no new one, so a repeated failed launch never replaces the
/// state from before the update. A marker that stayed after its update completed does not keep an old snapshot. The folder must be in
/// the no-backup storage of the app.
/// </summary>
/// <param name="folder">The recovery folder. The open creates it.</param>
/// <param name="freeBytes">Gives the free bytes of the storage of a folder.</param>
public sealed class MigrationRecovery(string folder, Func<string, long> freeBytes)
{
    private const string MADE = "made";
    private const string KEPT = "kept";
    private const string LOW_STORAGE = "low storage";

    /// <summary>The free space that must stay after the snapshot and the schema steps, in bytes.</summary>
    private const long RESERVE = 64L * 1024 * 1024;

    private readonly string _folder = string.IsNullOrWhiteSpace(folder) ? throw new ArgumentException("The recovery folder is empty.", nameof(folder)) : folder;
    private readonly Func<string, long> _freeBytes = freeBytes ?? throw new ArgumentNullException(nameof(freeBytes));

    /// <summary>Gets the path of the snapshot file.</summary>
    public string SnapshotPath => Path.Combine(_folder, "pre-migration.db");

    /// <summary>Gets a value indicating whether a snapshot exists.</summary>
    public bool HasSnapshot => File.Exists(SnapshotPath);

    /// <summary>Gets a value indicating whether a schema change started after the snapshot and did not complete.</summary>
    public bool IsMigrationPending => File.Exists(MarkerPath);

    private string MarkerPath => Path.Combine(_folder, "migration-pending");

    /// <summary>
    /// Gives the free space that a schema change of a store needs: two times the store and its write-ahead log, plus a
    /// reserve. The snapshot takes one copy, and a schema step can rewrite a table.
    /// </summary>
    /// <param name="databasePath">The path of the store.</param>
    /// <returns>The bytes.</returns>
    public static long RequiredBytes(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        return (2 * (FileSize(databasePath) + FileSize(databasePath + "-wal"))) + RESERVE;
    }

    /// <summary>
    /// Makes and verifies the snapshot before the first schema step, when the store has an older schema. A new store and a
    /// current store need no snapshot. When a schema change is pending, the open keeps the snapshot that exists.
    /// </summary>
    /// <param name="connection">The open connection to the store, with no transaction.</param>
    /// <param name="databasePath">The path of the store.</param>
    /// <param name="current">The stored schema version.</param>
    /// <param name="target">The schema version of this build.</param>
    /// <param name="logger">The logger.</param>
    /// <exception cref="StoreMigrationException">The free space is too small, or the snapshot could not be made or verified. No schema step ran.</exception>
    internal void Prepare(SqliteConnection connection, string databasePath, long current, long target, ILogger logger)
    {
        if (current <= 0 || current >= target)
        {
            return;
        }

        if (IsPendingBelowTarget(current))
        {
            StoreLog.Snapshot(logger, KEPT, current);
            return;
        }

        try
        {
            _ = Directory.CreateDirectory(_folder);
            if (_freeBytes(_folder) < RequiredBytes(databasePath))
            {
                StoreLog.SnapshotFailed(logger, LOW_STORAGE, current);
                throw new StoreMigrationException(current, target, StoreMigrationFailure.LowStorage, innerException: null);
            }

            MakeSnapshot(connection, current);
            WriteMarker(target);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SqliteException or InvalidDataException)
        {
            StoreLog.SnapshotFailed(logger, exception.GetType().Name, current);
            throw new StoreMigrationException(current, target, StoreMigrationFailure.SnapshotFailed, exception);
        }

        StoreLog.Snapshot(logger, MADE, current);
    }

    /// <summary>Ends the pending schema change after the last step. The snapshot stays until the next update replaces it.</summary>
    internal void Complete()
    {
        try
        {
            File.Delete(MarkerPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The marker names the completed target version, so the next update ignores it and makes a new snapshot.
        }
    }

    /// <summary>
    /// Tells whether an earlier update that has not completed made the snapshot. The marker holds the target version of
    /// that update. A marker that cannot be read counts as pending, because then the snapshot is the safer copy to keep.
    /// </summary>
    /// <param name="current">The stored schema version.</param>
    /// <returns>True when the snapshot must stay.</returns>
    private bool IsPendingBelowTarget(long current)
    {
        if (!IsMigrationPending)
        {
            return false;
        }

        try
        {
            string text = File.ReadAllText(MarkerPath, Encoding.ASCII).Trim();
            return !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long target) || current < target;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static long FileSize(string path)
    {
        FileInfo file = new(path);
        return file.Exists ? file.Length : 0;
    }

    private static void DeleteDatabase(string path)
    {
        foreach (string suffix in (ReadOnlySpan<string>)["", "-wal", "-shm", "-journal"])
        {
            File.Delete(path + suffix);
        }
    }

    private static SqliteConnection OpenFile(string path, SqliteOpenMode mode)
    {
        SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static bool PassesIntegrityCheck(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        return string.Equals(command.ExecuteScalar() as string, "ok", StringComparison.Ordinal);
    }

    private static long SchemaVersion(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static List<string> Tables(SqliteConnection connection)
    {
        List<string> tables = [];
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name;";
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "The table name comes from sqlite_master of the store, and the identifier is quoted. SQLite cannot bind an identifier.")]
    private static long CountRows(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM \"" + table.Replace("\"", "\"\"", StringComparison.Ordinal) + "\";";
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Copies the store to a temporary file, verifies the copy and renames it to the snapshot. The copy must pass the
    /// integrity check, have the stored schema version, and have the tables and the row counts of the store.
    /// </summary>
    /// <param name="connection">The open connection to the store.</param>
    /// <param name="current">The stored schema version.</param>
    /// <exception cref="InvalidDataException">The copy is not the same as the store.</exception>
    private void MakeSnapshot(SqliteConnection connection, long current)
    {
        string temporary = SnapshotPath + ".tmp";
        DeleteDatabase(temporary);
        using (SqliteConnection copy = OpenFile(temporary, SqliteOpenMode.ReadWriteCreate))
        {
            connection.BackupDatabase(copy);
        }

        using (SqliteConnection copy = OpenFile(temporary, SqliteOpenMode.ReadOnly))
        {
            bool valid = PassesIntegrityCheck(copy) && SchemaVersion(copy) == current;
            List<string> tables = Tables(connection);
            valid = valid && tables.SequenceEqual(Tables(copy), StringComparer.Ordinal) && tables.TrueForAll(table => CountRows(connection, table) == CountRows(copy, table));
            if (!valid)
            {
                throw new InvalidDataException("The recovery snapshot is not the same as the store.");
            }
        }

        DeleteDatabase(SnapshotPath);
        File.Move(temporary, SnapshotPath);
    }

    /// <summary>Writes the marker durably: a new file, a flush to the disk and a rename.</summary>
    /// <param name="version">The target schema version of the update.</param>
    private void WriteMarker(long version)
    {
        string temporary = MarkerPath + ".tmp";
        using (FileStream stream = new(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(Encoding.ASCII.GetBytes(version.ToString(CultureInfo.InvariantCulture)));
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporary, MarkerPath, overwrite: true);
    }
}
