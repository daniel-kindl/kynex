using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// STR-001, AC-008 and AC-025 (`IT`): strength analytics read the stored workouts. A historical correction and a
/// deletion change the next result. A restart gives the same exact result. A warm-up set stays a warm-up set.
/// </summary>
public sealed class WorkoutProgressStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 6, 0, 0, TimeSpan.Zero);
    private static readonly Guid s_assistedPullUp = BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "assisted-pull-up", StringComparison.Ordinal)).Id;

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public WorkoutProgressStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task Str001FixtureThreeGivesTheSameExactOutputsFromTheStoreBeforeAndAfterACorrectionAndARestart()
    {
        (Guid sessionId, Guid setId) = await OneSetAsync(TwoWorkouts.Bench, Measurements.Lift(50m, 10));

        StrengthVolume before = await VolumeAsync();
        Assert.Equal(500m, before.Total);
        Assert.Equal(250m, before.ShareOf(MuscleGroup.Chest));
        Assert.Equal(250m, before.ShareOf(MuscleGroup.Triceps));
        Assert.Equal(0m, before.ShareOf(MuscleGroup.Shoulders));

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().Corrections.CorrectSetAsync(sessionId, setId, Measurements.Lift(40m, 10), Cancel)).Outcome);

        StrengthVolume after = await VolumeAsync();
        Assert.Equal(400m, after.Total);
        Assert.Equal(200m, after.ShareOf(MuscleGroup.Chest));
        Assert.Equal(200m, after.ShareOf(MuscleGroup.Triceps));
        Assert.Equal(0m, after.ShareOf(MuscleGroup.Shoulders));
    }

    [Fact]
    public async Task Str001FixtureFourMovesTheAssistanceRecordAfterACorrectionInTheStore()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, s_assistedPullUp, Cancel)).Outcome);
        Guid twenty = await RecordAsync(sessions, sessionId, activityId, Assisted(20m));
        Guid twentyFive = await RecordAsync(sessions, sessionId, activityId, Assisted(25m));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel)).Outcome);
        ExerciseKey key = ExerciseKey.Of(Assert.Single((await _store.Sessions().ListCompletedAsync(Cancel))[0].Activities).Exercise!);

        Assert.Equal(twenty, Assert.Single(StrengthMetrics.Records(await _store.Sessions().ListCompletedAsync(Cancel), key)).SetId);
        Assert.Equal(0m, (await VolumeAsync()).Total);

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().Corrections.CorrectSetAsync(sessionId, twenty, Assisted(30m), Cancel)).Outcome);

        Assert.Equal(twentyFive, Assert.Single(StrengthMetrics.Records(await _store.Sessions().ListCompletedAsync(Cancel), key)).SetId);
        Assert.Equal(0m, (await VolumeAsync()).Total);
    }

    [Fact]
    public async Task ADeletedWorkoutGivesTheRecordToTheNextBestStoredSet()
    {
        (Guid best, Guid bestSet) = await OneSetAsync(TwoWorkouts.Bench, Measurements.Lift(100m, 5));
        (_, Guid nextSet) = await OneSetAsync(TwoWorkouts.Bench, Measurements.Lift(95m, 5));
        ExerciseKey key = ExerciseKey.Of((await _store.Sessions().ListCompletedAsync(Cancel))[0].Activities[0].Exercise!);
        Assert.Equal(bestSet, Assert.Single(StrengthMetrics.Records(await _store.Sessions().ListCompletedAsync(Cancel), key)).SetId);

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().DeleteAsync(best, Cancel)).Outcome);

        Assert.Equal(nextSet, Assert.Single(StrengthMetrics.Records(await _store.Sessions().ListCompletedAsync(Cancel), key)).SetId);
        Assert.Equal(475m, (await VolumeAsync()).Total);
    }

    [Fact]
    public async Task AWarmUpSetSurvivesARestartAndAddsNoVolume()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, TwoWorkouts.Bench, Cancel)).Outcome);
        Guid warmUp = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, warmUp, Measurements.Lift(40m, 8), isWarmup: true, Cancel)).Outcome);
        Guid working = await RecordAsync(sessions, sessionId, activityId, Measurements.Lift(60m, 5));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CorrectSetAsync(sessionId, warmUp, Measurements.Lift(45m, 8), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel)).Outcome);

        WorkoutSession stored = (await _store.Sessions().FindAsync(sessionId, Cancel))!;
        IReadOnlyList<WorkingSet> sets = Assert.Single(stored.Activities).Sets;
        Assert.Equal([warmUp, working], sets.Select(static set => set.Id));
        Assert.Equal([true, false], sets.Select(static set => set.IsWarmup));
        Assert.Equal(45m, sets[0].Measurement.Weight!.Kilograms);
        Assert.Equal(300m, (await VolumeAsync()).Total);
        Assert.Equal(1, _database.Scalar($"SELECT warmup FROM working_set WHERE id = '{warmUp}';"));
        Assert.Equal(0, _database.Scalar($"SELECT warmup FROM working_set WHERE id = '{working}';"));
    }

    private static SetMeasurement Assisted(decimal kilograms)
    {
        return Measurements.Of(MeasurementForm.AssistedReps, kilograms, repetitions: 8, seconds: null);
    }

    private static async Task<Guid> RecordAsync(WorkoutSessionCommands sessions, Guid sessionId, Guid activityId, SetMeasurement measurement)
    {
        Guid setId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, setId, measurement, Cancel).ConfigureAwait(false)).Outcome);
        return setId;
    }

    private async Task<(Guid SessionId, Guid SetId)> OneSetAsync(Guid exerciseId, SetMeasurement measurement)
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, exerciseId, Cancel).ConfigureAwait(false)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(5));
        Guid setId = await RecordAsync(sessions, sessionId, activityId, measurement).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false)).Outcome);
        _clock.Advance(TimeSpan.FromDays(1));
        return (sessionId, setId);
    }

    /// <summary>Opens the store again, as a new process does, and reads the volume of the completed workouts.</summary>
    private async Task<StrengthVolume> VolumeAsync()
    {
        return StrengthMetrics.Volume(await _store.Sessions().ListCompletedAsync(Cancel).ConfigureAwait(false));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
}
