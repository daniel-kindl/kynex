using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class MigrationSnapshotTests : IDisposable
{
    private const string MARKER = "marker-5d1a-private-note";
    private const string NOTE = "CREATE TABLE note (text TEXT NOT NULL);";

    private readonly TemporaryDatabase _database = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("kynex-recovery-").FullName;
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private long _freeBytes = long.MaxValue;

    public void Dispose()
    {
        _database.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void AnUpdateMakesAVerifiedSnapshotBeforeTheFirstStep()
    {
        MigrationRecovery recovery = Recovery();
        _ = Open(recovery, Step(1, NOTE));
        _database.Execute($"INSERT INTO note VALUES ('{MARKER}');");

        _ = Open(recovery, Step(1, NOTE), Step(2, "CREATE TABLE extra (value INTEGER); DELETE FROM note;"));

        Assert.Equal(2, _database.Scalar("PRAGMA user_version"));
        Assert.True(recovery.HasSnapshot);
        Assert.False(recovery.IsMigrationPending);
        Assert.Equal(1, SnapshotScalar(recovery, "PRAGMA user_version"));
        Assert.Equal(1, SnapshotScalar(recovery, $"SELECT count(*) FROM note WHERE text = '{MARKER}'"));
        Assert.Equal(0, SnapshotScalar(recovery, "SELECT count(*) FROM sqlite_master WHERE name = 'extra'"));
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal("StoreSnapshot", entry.EventId.Name);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("made", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(MARKER, entry.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(_folder, entry.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public void ANewStoreAndACurrentStoreMakeNoSnapshot()
    {
        MigrationRecovery recovery = Recovery();

        _ = Open(recovery, Step(1, NOTE), Step(2, "CREATE TABLE extra (value INTEGER);"));
        _ = Open(recovery, Step(1, NOTE), Step(2, "CREATE TABLE extra (value INTEGER);"));

        Assert.False(recovery.HasSnapshot);
        Assert.False(recovery.IsMigrationPending);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public void AFailedStepKeepsTheFullPreMigrationStateInTheSnapshot()
    {
        MigrationRecovery recovery = Recovery();
        _ = Open(recovery, Step(1, NOTE));
        _database.Execute($"INSERT INTO note VALUES ('{MARKER}');");

        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => Open(recovery, FailingUpdate()));

        Assert.Equal(StoreMigrationFailure.StepFailed, failure.Reason);
        Assert.Equal(2, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM note"));
        Assert.True(recovery.IsMigrationPending);
        Assert.Equal(1, SnapshotScalar(recovery, "PRAGMA user_version"));
        Assert.Equal(1, SnapshotScalar(recovery, $"SELECT count(*) FROM note WHERE text = '{MARKER}'"));

        // The old version can open a copy of the snapshot: the pre-migration state is recoverable.
        using TemporaryDatabase restored = new();
        File.Copy(recovery.SnapshotPath, restored.Path);
        _ = SqliteWorkoutStore.Open(restored.Path, _logger, [Step(1, NOTE)]);
        Assert.Equal(1, restored.Scalar($"SELECT count(*) FROM note WHERE text = '{MARKER}'"));
    }

    [Fact]
    public void ARepeatedFailedOpenKeepsTheFirstSnapshot()
    {
        MigrationRecovery recovery = Recovery();
        _ = Open(recovery, Step(1, NOTE));
        _database.Execute($"INSERT INTO note VALUES ('{MARKER}');");
        _ = Assert.Throws<StoreMigrationException>(() => Open(recovery, FailingUpdate()));

        _ = Assert.Throws<StoreMigrationException>(() => Open(recovery, FailingUpdate()));

        Assert.True(recovery.IsMigrationPending);
        Assert.Equal(1, SnapshotScalar(recovery, "PRAGMA user_version"));
        Assert.Equal(1, SnapshotScalar(recovery, $"SELECT count(*) FROM note WHERE text = '{MARKER}'"));
        Assert.Contains(_logger.Entries, static entry => string.Equals(entry.EventId.Name, "StoreSnapshot", StringComparison.Ordinal) && entry.Message.Contains("kept", StringComparison.Ordinal));
    }

    [Fact]
    public void ASuccessfulOpenAfterAFailureEndsThePendingMigrationAndTheNextUpdateReplacesTheSnapshot()
    {
        MigrationRecovery recovery = Recovery();
        _ = Open(recovery, Step(1, NOTE));
        _ = Assert.Throws<StoreMigrationException>(() => Open(recovery, FailingUpdate()));

        _ = Open(recovery, Step(1, NOTE), Step(2, "DELETE FROM note;"), Step(3, "CREATE TABLE fixed (value INTEGER);"));

        Assert.Equal(3, _database.Scalar("PRAGMA user_version"));
        Assert.False(recovery.IsMigrationPending);
        Assert.Equal(1, SnapshotScalar(recovery, "PRAGMA user_version"));

        _ = Open(
            recovery,
            Step(1, NOTE),
            Step(2, "DELETE FROM note;"),
            Step(3, "CREATE TABLE fixed (value INTEGER);"),
            Step(4, "CREATE TABLE later (value INTEGER);"));

        Assert.False(recovery.IsMigrationPending);
        Assert.Equal(3, SnapshotScalar(recovery, "PRAGMA user_version"));
    }

    [Fact]
    public void AMarkerThatStayedAfterACompletedUpdateDoesNotKeepTheOldSnapshot()
    {
        MigrationRecovery recovery = Recovery();
        _ = Open(recovery, Step(1, NOTE));
        _ = Open(recovery, Step(1, NOTE), Step(2, "CREATE TABLE extra (value INTEGER);"));

        // The update to schema 2 completed, but the marker was not deleted. Then the user logged more data.
        File.WriteAllText(Path.Combine(_folder, "migration-pending"), "2");
        _database.Execute($"INSERT INTO note VALUES ('{MARKER}');");

        _ = Assert.Throws<StoreMigrationException>(() => Open(
            recovery,
            Step(1, NOTE),
            Step(2, "CREATE TABLE extra (value INTEGER);"),
            Step(3, "DELETE FROM note;"),
            Step(4, "INSERT INTO missing VALUES (1);")));

        Assert.True(recovery.IsMigrationPending);
        Assert.Equal(2, SnapshotScalar(recovery, "PRAGMA user_version"));
        Assert.Equal(1, SnapshotScalar(recovery, $"SELECT count(*) FROM note WHERE text = '{MARKER}'"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a version")]
    [InlineData("-3")]
    public void AMarkerThatCannotBeReadKeepsTheFirstSnapshot(string text)
    {
        MigrationRecovery recovery = Recovery();
        _ = Open(recovery, Step(1, NOTE));
        _database.Execute($"INSERT INTO note VALUES ('{MARKER}');");
        _ = Assert.Throws<StoreMigrationException>(() => Open(recovery, FailingUpdate()));
        File.WriteAllText(Path.Combine(_folder, "migration-pending"), text);

        _ = Assert.Throws<StoreMigrationException>(() => Open(recovery, FailingUpdate()));

        Assert.True(recovery.IsMigrationPending);
        Assert.Equal(1, SnapshotScalar(recovery, "PRAGMA user_version"));
        Assert.Equal(1, SnapshotScalar(recovery, $"SELECT count(*) FROM note WHERE text = '{MARKER}'"));
    }

    [Fact]
    public void TooLittleFreeSpaceStopsTheUpdateWithNoChange()
    {
        MigrationRecovery recovery = Recovery();
        _ = Open(recovery, Step(1, NOTE));
        _database.Execute($"INSERT INTO note VALUES ('{MARKER}');");
        _freeBytes = 64L * 1024 * 1024;

        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => Open(recovery, Step(1, NOTE), Step(2, "DELETE FROM note;")));

        Assert.Equal(StoreMigrationFailure.LowStorage, failure.Reason);
        Assert.Equal(1, failure.FromVersion);
        Assert.Equal(2, failure.TargetVersion);
        Assert.Equal(1, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(1, _database.Scalar($"SELECT count(*) FROM note WHERE text = '{MARKER}'"));
        Assert.False(recovery.HasSnapshot);
        Assert.False(recovery.IsMigrationPending);
        LogEntry entry = Assert.Single(_logger.Entries, static entry => string.Equals(entry.EventId.Name, "StoreSnapshotFailed", StringComparison.Ordinal));
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains("low storage", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASnapshotThatCannotBeMadeStopsTheUpdateWithNoChange()
    {
        string blocked = Path.Combine(_folder, "blocked");
        File.WriteAllText(blocked, "not a folder");
        MigrationRecovery recovery = new(blocked, _ => _freeBytes);
        _ = Open(recovery, Step(1, NOTE));
        _database.Execute($"INSERT INTO note VALUES ('{MARKER}');");

        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => Open(recovery, Step(1, NOTE), Step(2, "DELETE FROM note;")));

        Assert.Equal(StoreMigrationFailure.SnapshotFailed, failure.Reason);
        Assert.Equal(1, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(1, _database.Scalar($"SELECT count(*) FROM note WHERE text = '{MARKER}'"));
        LogEntry entry = Assert.Single(_logger.Entries, static entry => string.Equals(entry.EventId.Name, "StoreSnapshotFailed", StringComparison.Ordinal));
        Assert.Contains("not made", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(_folder, entry.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public void AStoreFromANewerVersionReportsTheNewerSchema()
    {
        MigrationRecovery recovery = Recovery();
        _ = Open(recovery, Step(1, NOTE), Step(2, "CREATE TABLE extra (value INTEGER);"));

        StoreMigrationException failure = Assert.Throws<StoreMigrationException>(() => Open(recovery, Step(1, NOTE)));

        Assert.Equal(StoreMigrationFailure.NewerSchema, failure.Reason);
        Assert.False(recovery.HasSnapshot);
    }

    public static TheoryData<int> HistoricalSchemas()
    {
        TheoryData<int> versions = [];
        foreach (StoreMigration step in StoreSchema.Migrations.SkipLast(1))
        {
            versions.Add(step.Version);
        }

        return versions;
    }

    [Theory]
    [MemberData(nameof(HistoricalSchemas))]
    public void AnUpdateFromEachHistoricalSchemaReachesTheCurrentSchemaOnceAndKeepsASnapshot(int version)
    {
        MigrationRecovery recovery = Recovery();
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Where(step => step.Version <= version)]);

        _ = SqliteWorkoutStore.Open(_database.Path, recovery, _logger);
        string schema = Schema();
        _ = SqliteWorkoutStore.Open(_database.Path, recovery, _logger);

        Assert.Equal(StoreSchema.Migrations[^1].Version, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(schema, Schema());
        Assert.Equal(version, SnapshotScalar(recovery, "PRAGMA user_version"));
        Assert.False(recovery.IsMigrationPending);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM pragma_foreign_key_check"));
        using SqliteConnection connection = _database.OpenRaw();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        Assert.Equal("ok", command.ExecuteScalar());
    }

    [Fact]
    public async System.Threading.Tasks.Task AnUpdateFromTheOldestSchemaKeepsTheLoggedSets()
    {
        MigrationRecovery recovery = Recovery();
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [StoreSchema.Migrations[0]]);
        _database.Execute(string.Join(
            ' ',
            "INSERT INTO workout_session VALUES ('9b4f61e2-0c1d-4f7e-9a51-3e2d8b7c6a10', 'completed');",
            "INSERT INTO session_active_period VALUES ('9b4f61e2-0c1d-4f7e-9a51-3e2d8b7c6a10', 0, '2026-01-05T07:00:00.0000000+00:00', '2026-01-05T08:00:00.0000000+00:00');",
            "INSERT INTO session_activity VALUES ('1c2e3f40-5a6b-4c7d-8e9f-0a1b2c3d4e5f', '9b4f61e2-0c1d-4f7e-9a51-3e2d8b7c6a10', 0, 'Squat');",
            "INSERT INTO working_set VALUES ('2d3e4f50-6a7b-4c8d-9e0f-1a2b3c4d5e6f', '1c2e3f40-5a6b-4c7d-8e9f-0a1b2c3d4e5f', 0, '100', 5, '2026-01-05T07:10:00.0000000+00:00');",
            "INSERT INTO working_set VALUES ('3e4f5061-7a8b-4c9d-8e1f-2a3b4c5d6e7f', '1c2e3f40-5a6b-4c7d-8e9f-0a1b2c3d4e5f', 1, '102.5', 4, '2026-01-05T07:14:00.0000000+00:00');"));

        SqliteWorkoutStore store = SqliteWorkoutStore.Open(_database.Path, recovery, _logger);

        WorkoutSession? session = await store.FindAsync(new Guid(0x9b4f61e2, 0x0c1d, 0x4f7e, 0x9a, 0x51, 0x3e, 0x2d, 0x8b, 0x7c, 0x6a, 0x10), TestContext.Current.CancellationToken);
        Assert.NotNull(session);
        Assert.Equal(2, session.Activities.Single().Sets.Count);
        Assert.Equal(2, SnapshotScalar(recovery, "SELECT count(*) FROM working_set"));
    }

    private MigrationRecovery Recovery()
    {
        return new MigrationRecovery(_folder, _ => _freeBytes);
    }

    private SqliteWorkoutStore Open(MigrationRecovery recovery, params StoreMigration[] steps)
    {
        return SqliteWorkoutStore.Open(_database.Path, _logger, steps, recovery);
    }

    private static StoreMigration[] FailingUpdate()
    {
        return [Step(1, NOTE), Step(2, "DELETE FROM note;"), Step(3, "INSERT INTO missing VALUES (1);")];
    }

    private string Schema()
    {
        return string.Join('\n', Rows("SELECT type || ' ' || name || ' ' || coalesce(sql, '') FROM sqlite_master ORDER BY type, name"));
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Only test code calls this method, with SQL that the test wrote.")]
    private List<string> Rows(string sql)
    {
        List<string> rows = [];
        using SqliteConnection connection = _database.OpenRaw();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Only test code calls this method, with SQL that the test wrote.")]
    private static long SnapshotScalar(MigrationRecovery recovery, string sql)
    {
        using SqliteConnection connection = new($"Data Source={recovery.SnapshotPath};Mode=ReadOnly;Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static StoreMigration Step(int version, string sql)
    {
        return new StoreMigration(version, sql);
    }
}
