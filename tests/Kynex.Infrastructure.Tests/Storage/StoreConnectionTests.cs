using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoreConnectionTests : IDisposable
{
    private const int SQLITE_CONSTRAINT_FOREIGNKEY = 787;
    private const long SYNCHRONOUS_FULL = 2;

    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public void AStoreConnectionRefusesASetWithoutItsActivity()
    {
        SqliteWorkoutStore store = Open();
        using SqliteConnection connection = store.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, completed_utc) "
            + "VALUES ('set', 'missing-activity', 0, '50', 5, '2026-12-04T18:00:00.0000000+00:00');";

        SqliteException failure = Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());

        Assert.Equal(SQLITE_CONSTRAINT_FOREIGNKEY, failure.SqliteExtendedErrorCode);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM working_set"));
    }

    [Fact]
    public void AStoreConnectionWritesACommitDurably()
    {
        SqliteWorkoutStore store = Open();
        using SqliteConnection connection = store.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA synchronous;";

        Assert.Equal(SYNCHRONOUS_FULL, command.ExecuteScalar());
    }

    [Fact]
    public async Task AReadDoesNotWaitForAWriteThatIsInProgress()
    {
        SqliteWorkoutStore store = Open();
        WorkoutSessionCommands commands = new(store, new ManualTimeProvider(T0));
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        await using SqliteConnection writer = StartWrite();

        WorkoutSession? found = await store.FindAsync(sessionId, Cancel).WaitAsync(TimeSpan.FromSeconds(10), Cancel);
        WorkoutSession? open = await store.FindOpenAsync(Cancel).WaitAsync(TimeSpan.FromSeconds(10), Cancel);

        Assert.Equal(WorkoutSessionState.Active, found!.State);
        Assert.Equal(sessionId, open!.Id);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task AReadOnlyUnitDoesNotWaitForAWriteThatIsInProgress()
    {
        SqliteWorkoutStore store = Open();
        WorkoutSessionCommands commands = new(store, new ManualTimeProvider(T0));
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        await using SqliteConnection writer = StartWrite();

        WorkoutSession? found = await store.ReadAsync("read", unit => unit.Find(sessionId), Cancel).WaitAsync(TimeSpan.FromSeconds(10), Cancel);

        Assert.Equal(WorkoutSessionState.Active, found!.State);
        Assert.Empty(_logger.Entries);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>Starts a write transaction that changes the session and does not commit while the connection is open.</summary>
    private SqliteConnection StartWrite()
    {
        SqliteConnection connection = _database.OpenRaw();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "BEGIN IMMEDIATE; UPDATE workout_session SET state = 'discarded';";
        _ = command.ExecuteNonQuery();
        return connection;
    }

    private SqliteWorkoutStore Open()
    {
        return SqliteWorkoutStore.Open(_database.Path, _logger);
    }
}
