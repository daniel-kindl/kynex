using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// R5: an exercise that the user adds to a workout starts with the working sets of the newest completed workout that has
/// it, as targets. A warm-up set is left out, as in a repeat. The store records no set that the user did not confirm.
/// </summary>
public sealed class LastTimeTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    private readonly TestStore _store;

    public LastTimeTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AnAddedExerciseGetsTheWorkingSetsOfTheNewestCompletedWorkoutAsTargetsAndNoSet()
    {
        Guid squat = await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps);
        _ = await FinishedAsync(squat, (90m, 8, false), (95m, 6, false));
        _clock.Advance(TimeSpan.FromDays(2));
        _ = await FinishedAsync(squat, (40m, 10, true), (100m, 5, false), (105m, 4, false));
        _clock.Advance(TimeSpan.FromDays(2));
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, Guid.NewGuid(), squat, Cancel)).Outcome);

        SessionActivity added = Assert.Single((await sessions.FindAsync(sessionId, Cancel))!.Activities);
        Assert.Equal([Measurements.Lift(100m, 5), Measurements.Lift(105m, 4)], added.Targets);
        Assert.Empty(added.Sets);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM working_set WHERE activity_id = '" + added.Id.ToString("D") + "'"));
    }

    [Fact]
    public async Task AnExerciseWithoutAnEarlierWorkoutHasNoTargets()
    {
        Guid squat = await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps);
        Guid press = await Exercises.CreateAsync(_database, "Press", MeasurementForm.WeightAndReps);
        _ = await FinishedAsync(press, (50m, 8, false));
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;

        _ = await sessions.AddActivityAsync(sessionId, Guid.NewGuid(), squat, Cancel);

        Assert.Empty(Assert.Single((await sessions.FindAsync(sessionId, Cancel))!.Activities).Targets);
        Assert.Null(await sessions.FindLastTimeAsync(ExerciseSnapshot.Of(await FindAsync(squat)), Cancel));
    }

    [Fact]
    public async Task ADiscardedWorkoutAndAWorkoutOfOnlyWarmUpSetsAreSkipped()
    {
        Guid squat = await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps);
        DateTimeOffset firstStart = _clock.GetUtcNow();
        _ = await FinishedAsync(squat, (100m, 5, false));
        _clock.Advance(TimeSpan.FromDays(1));
        _ = await FinishedAsync(squat, (40m, 10, true));
        _clock.Advance(TimeSpan.FromDays(1));
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid discarded = (await sessions.StartAsync(Cancel)).Session!.Id;
        _ = await sessions.AddActivityAsync(discarded, Guid.NewGuid(), squat, Cancel);
        Guid discardedActivity = (await sessions.FindAsync(discarded, Cancel))!.Activities[0].Id;
        _ = await sessions.RecordSetAsync(discarded, discardedActivity, Guid.NewGuid(), Measurements.Lift(200m, 1), Cancel);
        _ = await sessions.DiscardAsync(discarded, Cancel);

        LastTimeSets last = (await sessions.FindLastTimeAsync(ExerciseSnapshot.Of(await FindAsync(squat)), Cancel))!;

        Assert.Equal([Measurements.Lift(100m, 5)], last.Sets);
        Assert.Equal(firstStart, last.StartedUtc);
    }

    [Fact]
    public async Task ABuiltInExerciseIsMatchedAndANameAndFormMatchesAnActivityWithoutAnIdentifier()
    {
        Guid bench = BuiltInExercises.All.First(static exercise => string.Equals(exercise.BuiltInKey, "bench-press", StringComparison.Ordinal)).Id;
        _ = await FinishedAsync(bench, (60m, 8, false));
        Assert.Equal([Measurements.Lift(60m, 8)], (await _store.Sessions().FindLastTimeAsync(ExerciseSnapshot.Of(await FindAsync(bench)), Cancel))!.Sets);

        _ = _database.Scalar("UPDATE session_activity SET exercise_id = NULL, builtin_key = NULL; SELECT 0;");

        ExerciseSnapshot byName = new(exerciseId: Guid.NewGuid(), builtInKey: null, name: "bench PRESS", MeasurementForm.WeightAndReps);
        Assert.Equal([Measurements.Lift(60m, 8)], (await _store.Sessions().FindLastTimeAsync(byName, Cancel))!.Sets);
        ExerciseSnapshot otherForm = new(exerciseId: Guid.NewGuid(), builtInKey: null, name: "bench press", MeasurementForm.Reps);
        Assert.Null(await _store.Sessions().FindLastTimeAsync(otherForm, Cancel));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private async Task<ExerciseDefinition> FindAsync(Guid exerciseId)
    {
        return (await _store.Catalog().FindAsync(exerciseId, Cancel).ConfigureAwait(false))!;
    }

    private async Task<Guid> FinishedAsync(Guid exerciseId, params (decimal Kilograms, int Repetitions, bool IsWarmup)[] sets)
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, exerciseId, Cancel).ConfigureAwait(false)).Outcome);
        foreach ((decimal kilograms, int repetitions, bool isWarmup) in sets)
        {
            _clock.Advance(TimeSpan.FromMinutes(2));
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(kilograms, repetitions), isWarmup, Cancel).ConfigureAwait(false)).Outcome);
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false)).Outcome);
        return sessionId;
    }
}
