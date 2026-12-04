using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kynex.Infrastructure.Storage;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoreMigrationTests : IDisposable
{
    private const string MARKER = "marker-7f3c-private-note";

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public void ANewStoreHasTheCurrentSchemaVersion()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger);

        Assert.Equal(StoreSchema.Migrations[^1].Version, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM sqlite_master WHERE name = 'workout_session'"));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public void ANewStoreUsesWriteAheadLogging()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger);

        using Microsoft.Data.Sqlite.SqliteConnection connection = _database.OpenRaw();
        using Microsoft.Data.Sqlite.SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode";
        Assert.Equal("wal", command.ExecuteScalar());
    }

    [Fact]
    public void AnotherOpenKeepsTheDataAndTheVersion()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [Step(1, "CREATE TABLE note (text TEXT NOT NULL);")]);
        _database.Execute($"INSERT INTO note VALUES ('{MARKER}');");

        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [Step(1, "CREATE TABLE note (text TEXT NOT NULL);")]);

        Assert.Equal(1, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(1, _database.Scalar($"SELECT count(*) FROM note WHERE text = '{MARKER}'"));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public void AFailedMigrationKeepsTheOldVersionAndData()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [Step(1, "CREATE TABLE note (text TEXT NOT NULL);")]);
        _database.Execute($"INSERT INTO note VALUES ('{MARKER}');");

        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(
            _database.Path,
            _logger,
            [
                Step(1, "CREATE TABLE note (text TEXT NOT NULL);"),
                Step(2, "CREATE TABLE extra (value INTEGER); DELETE FROM note; INSERT INTO missing VALUES (1);"),
            ]));

        Assert.Equal(1, failure.FromVersion);
        Assert.Equal(2, failure.TargetVersion);
        Assert.Equal(1, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(1, _database.Scalar($"SELECT count(*) FROM note WHERE text = '{MARKER}'"));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM sqlite_master WHERE name = 'extra'"));
    }

    [Fact]
    public void AFailedMigrationCanRunAgainAfterTheFix()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [Step(1, "CREATE TABLE note (text TEXT NOT NULL);")]);
        _ = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(
            _database.Path,
            _logger,
            [Step(1, "CREATE TABLE note (text TEXT NOT NULL);"), Step(2, "INSERT INTO missing VALUES (1);")]));

        _ = SqliteWorkoutStore.Open(
            _database.Path,
            _logger,
            [Step(1, "CREATE TABLE note (text TEXT NOT NULL);"), Step(2, "CREATE TABLE extra (value INTEGER);")]);

        Assert.Equal(2, _database.Scalar("PRAGMA user_version"));
    }

    [Fact]
    public void AStoreFromANewerVersionIsNotChanged()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [Step(1, "CREATE TABLE note (text TEXT NOT NULL);")]);
        _database.Execute("PRAGMA user_version = 9;");

        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(
            _database.Path, _logger, [Step(1, "CREATE TABLE note (text TEXT NOT NULL);")]));

        Assert.Equal(9, failure.FromVersion);
        Assert.Equal(9, _database.Scalar("PRAGMA user_version"));
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains(new KeyValuePair<string, object?>("Outcome", "unsupported schema version"), entry.Fields);
    }

    [Fact]
    public void AFileThatIsNotADatabaseFailsAsAMigrationAndIsNotChanged()
    {
        byte[] content = NotADatabase();
        File.WriteAllBytes(_database.Path, content);

        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(_database.Path, _logger));

        Assert.Equal(-1, failure.FromVersion);
        Assert.Equal(content, File.ReadAllBytes(_database.Path));
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains(new KeyValuePair<string, object?>("Operation", "migrate"), entry.Fields);
    }

    [Fact]
    public void AFileThatIsNotADatabaseReportsTheCurrentSchemaVersionAsTheTarget()
    {
        File.WriteAllBytes(_database.Path, NotADatabase());

        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(_database.Path, _logger));

        Assert.Equal(StoreMigrationException.UnknownVersion, failure.FromVersion);
        Assert.Equal(StoreSchema.Migrations[^1].Version, failure.TargetVersion);
    }

    [Fact]
    public void AFailedStepReportsItsOwnVersionAsTheTarget()
    {
        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(
            _database.Path,
            _logger,
            [
                Step(1, "CREATE TABLE note (text TEXT NOT NULL);"),
                Step(2, "INSERT INTO missing VALUES (1);"),
                Step(3, "CREATE TABLE extra (value INTEGER);"),
            ]));

        Assert.Equal(1, failure.FromVersion);
        Assert.Equal(2, failure.TargetVersion);
        Assert.Equal(1, _database.Scalar("PRAGMA user_version"));
    }

    [Fact]
    public void AFailedStepReleasesTheDatabaseFile()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The test reads the open files of the process from /proc.");

        _ = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(
            _database.Path,
            _logger,
            [Step(1, "CREATE TABLE note (text TEXT NOT NULL);"), Step(2, "INSERT INTO missing VALUES (1);")]));

        AssertNotOpen(_database.Path);
    }

    [Fact]
    public void AFailedSchemaVersionReadReportsAnUnknownVersionAndTheTarget()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [Step(1, "CREATE TABLE note (text TEXT NOT NULL);")]);
        using Microsoft.Data.Sqlite.SqliteConnection writer = _database.OpenRaw();
        using (Microsoft.Data.Sqlite.SqliteCommand command = writer.CreateCommand())
        {
            command.CommandText = "BEGIN IMMEDIATE;";
            _ = command.ExecuteNonQuery();
        }

        // The open can read the file, but the migration cannot start its write transaction.
        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(
            _database.Path,
            _logger,
            [Step(1, "CREATE TABLE note (text TEXT NOT NULL);"), Step(2, "CREATE TABLE extra (value INTEGER);")],
            busyTimeoutSeconds: 1));

        Assert.Equal(StoreMigrationException.UnknownVersion, failure.FromVersion);
        Assert.Equal(2, failure.TargetVersion);
        _ = Assert.IsType<Microsoft.Data.Sqlite.SqliteException>(failure.InnerException);
    }

    [Fact]
    public void AFileThatSQLiteCannotReadIsReleasedAfterTheFailedOpen()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The test reads the open files of the process from /proc.");
        File.WriteAllBytes(_database.Path, NotADatabase());

        _ = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(_database.Path, _logger));

        AssertNotOpen(_database.Path);
    }

    [Fact]
    public void AFileThatCannotUseWriteAheadLoggingIsReleasedAfterTheFailedOpen()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The test reads the open files of the process from /proc.");
        _database.Execute("PRAGMA user_version = 1;");

        // SQLite opens a read-only file and sets synchronous, but it cannot switch the file to write-ahead logging.
        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(
            "file:" + _database.Path + "?mode=ro",
            _logger,
            [Step(1, "CREATE TABLE note (text TEXT NOT NULL);")]));

        Assert.Equal(StoreMigrationException.UnknownVersion, failure.FromVersion);
        Assert.Equal(1, failure.TargetVersion);
        _ = Assert.IsType<Microsoft.Data.Sqlite.SqliteException>(failure.InnerException);
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Contains(new KeyValuePair<string, object?>("Operation", "migrate"), entry.Fields);
        AssertNotOpen(_database.Path);
    }

    [Fact]
    public void AFailedMigrationLogsOneErrorWithOperationAndOutcomeOnly()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [Step(1, "CREATE TABLE note (text TEXT NOT NULL);")]);
        _database.Execute($"INSERT INTO note VALUES ('{MARKER}');");

        _ = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(
            _database.Path,
            _logger,
            [
                Step(1, "CREATE TABLE note (text TEXT NOT NULL);"),
                Step(2, $"INSERT INTO note SELECT text FROM note WHERE text = '{MARKER}'; INSERT INTO missing VALUES (1);"),
            ]));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("StoreOperationFailed", entry.EventId.Name);
        Assert.Equal(["Operation", "Outcome"], entry.FieldNames);
        Assert.Contains(new KeyValuePair<string, object?>("Operation", "migrate"), entry.Fields);
        Assert.DoesNotContain(MARKER, entry.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(_database.Path, entry.AllText, StringComparison.Ordinal);
    }

    /// <summary>Checks that no file handle of the process points to the database file or to its journal files.</summary>
    /// <param name="databasePath">The path of the database file.</param>
    private static void AssertNotOpen(string databasePath)
    {
        // A disposed connection stays open in the pool. A connection that was not disposed is not in the pool.
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        string[] open = [.. Directory.GetFiles("/proc/self/fd")
            .Select(static handle => new FileInfo(handle).LinkTarget)
            .OfType<string>()
            .Where(target => target.StartsWith(databasePath, StringComparison.Ordinal))];
        Assert.Empty(open);
    }

    private static byte[] NotADatabase()
    {
        return System.Text.Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("not a database file. ", 200)));
    }

    private static StoreMigration Step(int version, string sql)
    {
        return new StoreMigration(version, sql);
    }
}
