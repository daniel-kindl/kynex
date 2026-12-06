using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Core.Training;
using Kynex.Infrastructure.Tests.Storage;
using Xunit;
using static Kynex.Infrastructure.Tests.HealthSync.HealthSyncTestStore;

namespace Kynex.Infrastructure.Tests.HealthSync;

/// <summary>
/// AC-031 and invariant 7 (`IT`): the sync exports only completed workouts. A deletion through the commands deletes the
/// records of that workout. A local command does not wait for Health Connect. A store failure stops the run, and the
/// store reports it once.
/// </summary>
public sealed class HealthSyncCommandTests : IDisposable
{
    private readonly HealthSyncTestStore _test = new();
    private readonly FakeHealthPlatform _platform;
    private readonly TestStore _store;

    public HealthSyncCommandTests()
    {
        _platform = _test.Platform;
        _store = _test.Store;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _test.Dispose();
    }

    [Fact]
    public async Task AnOpenWorkoutIsNotExported()
    {
        _ = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;

        HealthSyncStatus status = await _test.RunAsync();

        Assert.Equal(HealthExportState.UpToDate, status.Export);
        Assert.Equal(0, _platform.WriteCalls);
        Assert.Empty(StoreRows.Read(_test.Database)["health_export"]);
    }

    [Fact]
    public async Task ADeletionThroughTheCommandsDeletesTheRecordsOfThatWorkoutOnly()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_store, _test.Clock);
        _ = await _test.RunAsync();

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().DeleteAsync(workouts.Evening, Cancel)).Outcome);
        _ = await _test.RunAsync();

        Assert.Equal(Ids(workouts.Morning, 0), _platform.OwnedIds(), StringComparer.Ordinal);
        Assert.Contains(workouts.Evening + " | 2 | 0 | 1", StoreRows.Read(_test.Database)["health_export"], StringComparer.Ordinal);
    }

    [Fact]
    public async Task ACommandDoesNotWaitForAHangingHealthConnect()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_store, _test.Clock);
        WorkoutSessionCommands sessions = _store.Sessions();
        using HealthConnectSync sync = _test.NewSync();
        sync.Watch(sessions);
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _platform.Gate = gate;

        SessionCommandResult corrected = await sessions.Corrections.ReplaceNotesAsync(workouts.Evening, "Tired", Cancel);
        Task idle = sync.WhenIdleAsync();

        Assert.Equal(SessionCommandOutcome.Applied, corrected.Outcome);
        Assert.False(idle.IsCompleted);
        _platform.Gate = null;
        gate.SetResult();
        await idle.WaitAsync(Cancel);
        Assert.Equal(2, _platform.Owned[HealthRecordMapping.SessionKey(workouts.Evening)].Version);
    }

    [Fact]
    public async Task AChangeOfAnOpenWorkoutStartsNoSync()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        using HealthConnectSync sync = _test.NewSync();
        sync.Watch(sessions);

        _ = await sessions.StartAsync(Cancel);
        await sync.WhenIdleAsync().WaitAsync(Cancel);

        Assert.Equal(0, _platform.AccessChecks);
    }

    [Fact]
    public async Task AStoreFailureStopsTheRunAndTheStoreReportsItOnce()
    {
        _ = await TwoWorkouts.CreateAsync(_store, _test.Clock);
        _test.Database.Execute("CREATE TRIGGER test_fail BEFORE INSERT ON health_export BEGIN SELECT RAISE(ABORT, 'test'); END;");

        HealthSyncStatus status = await _test.RunAsync();

        Assert.Equal(HealthExportState.Waiting, status.Export);
        Assert.Contains("store-failed WorkoutStoreException", _test.Listener.Events, StringComparer.Ordinal);
        LogEntry failure = Assert.Single(_test.Logger.Entries);
        Assert.Contains(new KeyValuePair<string, object?>("Operation", "health sync write"), failure.Fields);
    }
}
