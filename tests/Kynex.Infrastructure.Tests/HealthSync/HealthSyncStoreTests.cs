using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Infrastructure.HealthSync;
using Kynex.Infrastructure.Storage;
using Kynex.Infrastructure.Tests.Storage;
using Xunit;
using static Kynex.Infrastructure.Tests.HealthSync.HealthSyncTestStore;

namespace Kynex.Infrastructure.Tests.HealthSync;

/// <summary>
/// AC-030, AC-033 and invariants 8 and 9 (`IT`): the SQLite store keeps the ownership mapping and the retry queue across a
/// restart. A migration adds empty sync tables. The export tables hold no health data.
/// </summary>
public sealed class HealthSyncStoreTests : IDisposable
{
    private readonly HealthSyncTestStore _test = new();
    private readonly FakeHealthPlatform _platform;
    private readonly TemporaryDatabase _database;

    public HealthSyncStoreTests()
    {
        _platform = _test.Platform;
        _database = _test.Database;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _test.Dispose();
    }

    [Fact]
    public async Task TheSyncWritesEachCompletedWorkoutOnceAlsoAfterARestart()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_test.Store, _test.Clock);

        HealthSyncStatus first = await _test.RunAsync();
        HealthSyncStatus restarted = await _test.RunAsync();

        Assert.Equal(HealthExportState.UpToDate, first.Export);
        Assert.Equal(HealthExportState.UpToDate, restarted.Export);
        Assert.Equal(2, _platform.WriteCalls);
        string[] expected = [.. Ids(workouts.Morning, 0).Concat(Ids(workouts.Evening, 1)).Order(StringComparer.Ordinal)];
        Assert.Equal(expected, _platform.OwnedIds(), StringComparer.Ordinal);
        Assert.Equal(
            [workouts.Morning + " | 1 | 0 | 0", workouts.Evening + " | 1 | 1 | 0"],
            StoreRows.Read(_database)["health_export"].Order(StringComparer.Ordinal),
            StringComparer.Ordinal);
        Assert.Empty(StoreRows.Read(_database)["health_queue"]);
    }

    [Fact]
    public async Task TheQueueAndItsRetryStateSurviveARestart()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_test.Store, _test.Clock);
        _platform.UpsertFailures.Enqueue(HealthFailure.Transient);
        _ = await _test.RunAsync();

        HealthExportSnapshot snapshot = await new SqliteHealthSyncStore(_test.Store.Open()).ReadExportAsync(Cancel);

        DateTimeOffset now = _test.Clock.GetUtcNow();
        HealthQueueEntry failed = new(workouts.Morning, HealthQueueOperation.Upsert, 1, 1, now.AddSeconds(30), HealthFailure.Transient, IsTerminal: false);
        Assert.Equal([failed, HealthQueueEntry.New(workouts.Evening, HealthQueueOperation.Upsert, 1)], snapshot.Queue.OrderBy(entry => entry.SessionId == workouts.Morning ? 0 : 1));
        Assert.Equal(now, snapshot.ConnectedAt);
        _test.Clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(HealthExportState.UpToDate, (await _test.RunAsync()).Export);
        Assert.Contains("retry-succeeded Upsert 1", _test.Listener.Events, StringComparer.Ordinal);
    }

    [Fact]
    public async Task TheExportTablesHoldNoHealthData()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_test.Store, _test.Clock);
        _platform.UpsertFailures.Enqueue(HealthFailure.Rejected);
        _ = await _test.RunAsync();

        SortedDictionary<string, string[]> rows = StoreRows.Read(_database);

        // The morning workout keeps its reservation: no confirmed revision and no heart rate records.
        Assert.Equal(
            [workouts.Evening + " | 1 | 1 | 0", workouts.Morning + " | 0 | 0 | 0"],
            rows["health_export"].OrderDescending(StringComparer.Ordinal),
            StringComparer.Ordinal);
        Assert.Equal([workouts.Morning + " | 0 | 1 | 1 | NULL | 5 | 1"], rows["health_queue"], StringComparer.Ordinal);
        Assert.Equal(["1 | " + StoredValue.ToText(_test.Clock.GetUtcNow()) + " | " + _platform.CurrentToken + " | 0"], rows["health_sync_state"], StringComparer.Ordinal);
    }

    [Fact]
    public async Task AMigrationFromSchemaSixteenAddsEmptySyncTablesAndTheOldWorkoutsSync()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _test.Logger, [.. StoreSchema.Migrations.Take(16)]);
        Guid sessionId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state, revision) VALUES ('{sessionId}', 'completed', 3);"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', '{T0.AddMinutes(30):O}');");

        _ = _test.Store.Open();
        Assert.Empty(StoreRows.Read(_database)["health_export"]);
        Assert.Empty(StoreRows.Read(_database)["health_queue"]);
        Assert.Empty(StoreRows.Read(_database)["health_sync_state"]);
        Assert.Equal(StoreSchema.Migrations[^1].Version, _database.Scalar("PRAGMA user_version"));
        _ = await _test.RunAsync();

        Assert.Equal(3, _platform.Owned[HealthRecordMapping.SessionKey(sessionId)].Version);
    }
}
