using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Progress;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// HR-001 step 6 (`IT`): an explicit "Recalculate using current zones" adds a derived zone view. It changes no heart rate
/// entry, no workout row and no earlier view, and the newest view shows.
/// </summary>
public sealed class ZoneRecalculationStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 6, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;
    private readonly ZoneWorkouts _workouts;

    public ZoneRecalculationStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
        _workouts = new ZoneWorkouts(_store, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task ARecalculationAddsADerivedViewAndKeepsTheLedgerTheWorkoutAndTheOriginalSnapshot()
    {
        Guid sessionId = await _workouts.FinishedWithSamplesAsync();
        WorkoutProgress before = (await _store.Sessions().Progress.FindAsync(sessionId, Cancel))!;
        Assert.Equal(ZoneState.NotConfigured, before.HeartRate.Zones.State);
        await _store.Settings().SetZoneSettingsAsync(ZoneWorkouts.Settings(age: null, maximum: 200), Cancel);
        SortedDictionary<string, string[]> rowsBefore = StoreRows.Read(_database);

        Assert.Equal(ZoneRecalculation.Applied, await _store.Sessions().Progress.RecalculateAsync(sessionId, Cancel));

        string[] changes = StoreRows.Changes(rowsBefore, StoreRows.Read(_database));
        string added = Assert.Single(changes);
        Assert.StartsWith("+ session_zone_view: " + sessionId + " | 1 | maximum | 200 | 100 | 120 | 140 | 160 | 180 | 200 | ", added, StringComparison.Ordinal);
        WorkoutProgress after = (await _store.Sessions().Progress.FindAsync(sessionId, Cancel))!;
        Assert.Equal(0, after.Original!.Revision);
        Assert.False(after.Original.Zones.IsConfigured);
        Assert.Equal(1, after.Current!.Revision);
        Assert.True(after.Current.IsDerived);
        Assert.Equal(ZoneState.Calculated, after.HeartRate.Zones.State);
        Assert.Equal([0, 0, 2, 5, 0], after.HeartRate.Zones.Durations.Select(static duration => (int)duration.TotalSeconds));
        Assert.Equal(before.HeartRate.Covered, after.HeartRate.Covered);
        Assert.Equal(before.HeartRate.AverageBpm, after.HeartRate.AverageBpm);
        Assert.Equal(1, after.Session.Revision);
    }

    [Fact]
    public async Task ASecondRecalculationAddsTheNextRevisionAndTheNewestShows()
    {
        Guid sessionId = await _workouts.FinishedWithSamplesAsync();
        await _store.Settings().SetZoneSettingsAsync(ZoneWorkouts.Settings(age: null, maximum: 200), Cancel);
        Assert.Equal(ZoneRecalculation.Applied, await _store.Sessions().Progress.RecalculateAsync(sessionId, Cancel));
        await _store.Settings().SetZoneSettingsAsync(ZoneWorkouts.Settings(age: null, maximum: 150), Cancel);

        Assert.Equal(ZoneRecalculation.Applied, await _store.Sessions().Progress.RecalculateAsync(sessionId, Cancel));

        WorkoutProgress progress = (await _store.Sessions().Progress.FindAsync(sessionId, Cancel))!;
        Assert.Equal(2, progress.Current!.Revision);
        Assert.Equal(150, progress.Current.Zones.MaximumBpm);
        Assert.Equal(3, StoreRows.Read(_database)["session_zone_view"].Length);
    }

    [Fact]
    public async Task ARecalculationWithNoZonesAnOpenWorkoutOrAnUnknownWorkoutChangesNothing()
    {
        Guid finished = await _workouts.FinishedWithSamplesAsync();
        Guid open = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        Assert.Equal(ZoneRecalculation.NotConfigured, await _store.Sessions().Progress.RecalculateAsync(finished, Cancel));
        await _store.Settings().SetZoneSettingsAsync(ZoneWorkouts.Settings(age: null, maximum: 200), Cancel);
        SortedDictionary<string, string[]> withSettings = StoreRows.Read(_database);
        Assert.Equal(ZoneRecalculation.InvalidState, await _store.Sessions().Progress.RecalculateAsync(open, Cancel));
        Assert.Equal(ZoneRecalculation.NotFound, await _store.Sessions().Progress.RecalculateAsync(Guid.NewGuid(), Cancel));

        Assert.All(StoreRows.Changes(before, withSettings), static change => Assert.Contains("heart_rate_zone_setting", change, StringComparison.Ordinal));
        Assert.Empty(StoreRows.Changes(withSettings, StoreRows.Read(_database)));
    }

    [Fact]
    public async Task AWorkoutFromBeforeTheZoneStepHasNoSnapshotAndShowsNotConfiguredUntilARecalculation()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(16)]);
        Guid sessionId = Guid.NewGuid();
        Guid activityId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state, revision) VALUES ('{sessionId}', 'completed', 2);"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', '{T0.AddMinutes(30):O}');"
            + $"INSERT INTO session_activity (id, session_id, ordinal, exercise_name, measurement_form) VALUES ('{activityId}', '{sessionId}', 0, 'Bench press', 'weight-and-reps');"
            + $"INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, completed_utc) VALUES ('{Guid.NewGuid()}', '{activityId}', 0, '50', 10, '{T0.AddMinutes(5):O}');");

        WorkoutProgress progress = (await _store.Sessions().Progress.FindAsync(sessionId, Cancel))!;

        Assert.Equal(StoreSchema.Migrations[^1].Version, _database.Scalar("PRAGMA user_version"));
        Assert.Null(progress.Original);
        Assert.Null(progress.Current);
        Assert.Equal(ZoneState.NotConfigured, progress.HeartRate.Zones.State);
        Assert.False(Assert.Single(Assert.Single(progress.Session.Activities).Sets).IsWarmup);
        await _store.Settings().SetZoneSettingsAsync(ZoneWorkouts.Settings(age: null, maximum: 200), Cancel);
        Assert.Equal(ZoneRecalculation.Applied, await _store.Sessions().Progress.RecalculateAsync(sessionId, Cancel));
        WorkoutProgress recalculated = (await _store.Sessions().Progress.FindAsync(sessionId, Cancel))!;
        Assert.Null(recalculated.Original);
        Assert.Equal(1, recalculated.Current!.Revision);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
}
