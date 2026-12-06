using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// P-002 and HR-001 step 6 (`IT`): each workout freezes its zone snapshot when it starts. A settings change applies only to
/// later workouts. An explicit recalculation adds a derived view and changes no observation, no workout row and no
/// earlier view.
/// </summary>
public sealed class ZoneSnapshotStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 6, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;
    private readonly ZoneWorkouts _workouts;

    public ZoneSnapshotStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
        _workouts = new ZoneWorkouts(_store, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task TheShippedZoneSettingsAreTheDefaultsAndASavedChangeSurvivesARestart()
    {
        Assert.Equal(ZoneSettings.Default, await _store.Settings().GetZoneSettingsAsync(Cancel));

        await _store.Settings().SetZoneSettingsAsync(ZoneWorkouts.Settings(age: 35, maximum: 190, [55, 65, 75, 85, 92, 100]), Cancel);

        ZoneSettings stored = await _store.Settings().GetZoneSettingsAsync(Cancel);
        Assert.Equal(35, stored.Age);
        Assert.Equal(190, stored.MaximumBpm);
        Assert.Equal([55, 65, 75, 85, 92, 100], stored.Percents);
    }

    [Fact]
    public async Task EachStartFreezesTheSettingsOfThatMomentAndALaterChangeAppliesOnlyToLaterWorkouts()
    {
        await _store.Settings().SetZoneSettingsAsync(ZoneWorkouts.Settings(age: null, maximum: 200), Cancel);
        Guid first = await _workouts.FinishedAsync();
        await _store.Settings().SetZoneSettingsAsync(ZoneWorkouts.Settings(age: 40, maximum: null), Cancel);
        Guid repeat = await _workouts.FinishedAsync(sessions => sessions.RepeatAsync(first, Cancel));
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await _store.Routines().SaveSessionAsRoutineAsync(first, routineId, "Push", Cancel)).Outcome);
        await _store.Settings().SetZoneSettingsAsync(ZoneSettings.Default, Cancel);
        Guid fromRoutine = await _workouts.FinishedAsync(sessions => sessions.StartFromRoutineAsync(routineId, Cancel));

        WorkoutProgress firstProgress = (await _store.Sessions().Progress.FindAsync(first, Cancel))!;
        Assert.Equal(0, firstProgress.Original!.Revision);
        Assert.Equal(MaximumSource.Entered, firstProgress.Current!.Zones.Source);
        Assert.Equal([100, 120, 140, 160, 180, 200], firstProgress.Current.Zones.Boundaries);
        WorkoutProgress repeatProgress = (await _store.Sessions().Progress.FindAsync(repeat, Cancel))!;
        Assert.Equal(MaximumSource.AgeEstimate, repeatProgress.Current!.Zones.Source);
        Assert.Equal([90, 108, 126, 144, 162, 180], repeatProgress.Current.Zones.Boundaries);
        WorkoutProgress routineProgress = (await _store.Sessions().Progress.FindAsync(fromRoutine, Cancel))!;
        Assert.False(routineProgress.Current!.Zones.IsConfigured);
        Assert.Equal(ZoneState.NotConfigured, routineProgress.HeartRate.Zones.State);
        string[] views = StoreRows.Read(_database)["session_zone_view"];
        Assert.Equal(3, views.Length);
        _ = Assert.Single(views, view => view.StartsWith(first + " | 0 | maximum | 200 | ", StringComparison.Ordinal));
        _ = Assert.Single(views, view => view.StartsWith(repeat + " | 0 | age | 180 | ", StringComparison.Ordinal));
        _ = Assert.Single(views, view => view.StartsWith(fromRoutine + " | 0 | none | ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheStoreRefusesAChangeOrADeleteOfAZoneView()
    {
        Guid sessionId = await _workouts.FinishedAsync();

        _ = Assert.Throws<SqliteException>(() => _database.Execute($"UPDATE session_zone_view SET source = 'age', maximum_bpm = 180, boundary_0 = 90, boundary_1 = 108, boundary_2 = 126, boundary_3 = 144, boundary_4 = 162, boundary_5 = 180 WHERE session_id = '{sessionId}';"));
        _ = Assert.Throws<SqliteException>(() => _database.Execute($"DELETE FROM session_zone_view WHERE session_id = '{sessionId}';"));
        _ = Assert.Single(StoreRows.Read(_database)["session_zone_view"]);
    }

    [Fact]
    public async Task ADeletedWorkoutLosesItsZoneViews()
    {
        await _store.Settings().SetZoneSettingsAsync(ZoneWorkouts.Settings(age: null, maximum: 200), Cancel);
        Guid deleted = await _workouts.FinishedAsync();
        Assert.Equal(ZoneRecalculation.Applied, await _store.Sessions().Progress.RecalculateAsync(deleted, Cancel));
        Guid kept = await _workouts.FinishedAsync();

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().DeleteAsync(deleted, Cancel)).Outcome);

        string row = Assert.Single(StoreRows.Read(_database)["session_zone_view"]);
        Assert.StartsWith(kept + " | 0 | ", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheListHasEachCompletedWorkoutWithItsHeartRateTheNewestFirst()
    {
        Guid first = await _workouts.FinishedAsync();
        Guid second = await _workouts.FinishedWithSamplesAsync();
        _ = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;

        IReadOnlyList<WorkoutProgress> list = await _store.Sessions().Progress.ListAsync(Cancel);

        Assert.Equal([second, first], list.Select(static progress => progress.Session.Id));
        Assert.Equal(TimeSpan.FromSeconds(7), list[0].HeartRate.Covered);
        Assert.False(list[1].HeartRate.IsAvailable);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
}
