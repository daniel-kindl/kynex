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
/// R11: the exercise page reads each working set of an exercise in the completed workouts, the oldest workout first. It
/// matches an exercise as "Last time" does.
/// </summary>
public sealed class ExerciseSetQueryTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    private readonly TestStore _store;

    public ExerciseSetQueryTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task TheSetsOfAllCompletedWorkoutsComeInOrderWithTheStartOfTheirWorkout()
    {
        Guid squat = await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps);
        Guid press = await Exercises.CreateAsync(_database, "Press", MeasurementForm.WeightAndReps);
        Guid first = await FinishedAsync(squat, (40m, 10, true), (100m, 5, false), (90m, 8, false));
        _ = await FinishedAsync(press, (50m, 8, false));
        _clock.Advance(T0.AddDays(2) - _clock.GetUtcNow());
        Guid second = await FinishedAsync(squat, (102.5m, 5, false));

        IReadOnlyList<ExerciseSet> sets = await ReadAsync(await FindAsync(squat));

        Assert.Equal(
            [(first, T0, Measurements.Lift(100m, 5)), (first, T0, Measurements.Lift(90m, 8)), (second, T0.AddDays(2), Measurements.Lift(102.5m, 5))],
            sets.Select(static set => (set.SessionId, set.StartedAt, set.Measurement)));
        TimeSpan? offset = (await _store.Sessions().FindAsync(first, Cancel))!.UtcOffset;
        Assert.Equal(offset, sets[0].UtcOffset);
    }

    [Fact]
    public async Task AnOpenADiscardedAndADeletedWorkoutDoNotCount()
    {
        Guid squat = await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps);
        Guid deleted = await FinishedAsync(squat, (200m, 1, false));
        WorkoutSessionCommands sessions = _store.Sessions();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.DeleteAsync(deleted, Cancel)).Outcome);
        Guid discarded = await StartWithSetAsync(squat);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.DiscardAsync(discarded, Cancel)).Outcome);
        _ = await StartWithSetAsync(squat);

        Assert.Empty(await ReadAsync(await FindAsync(squat)));
    }

    [Fact]
    public async Task AnActivityWithoutAnIdentifierMatchesByNameAndForm()
    {
        Guid bench = BuiltInExercises.All.First(static exercise => string.Equals(exercise.BuiltInKey, "bench-press", StringComparison.Ordinal)).Id;
        _ = await FinishedAsync(bench, (60m, 8, false));
        _ = _database.Scalar("UPDATE session_activity SET exercise_id = NULL, builtin_key = NULL; SELECT 0;");

        _ = Assert.Single(await ReadAsync(new ExerciseSnapshot(Guid.NewGuid(), builtInKey: null, "bench PRESS", MeasurementForm.WeightAndReps)));
        Assert.Empty(await ReadAsync(new ExerciseSnapshot(Guid.NewGuid(), builtInKey: null, "bench press", MeasurementForm.Reps)));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private async Task<ExerciseSnapshot> FindAsync(Guid exerciseId)
    {
        return ExerciseSnapshot.Of((await _store.Catalog().FindAsync(exerciseId, Cancel).ConfigureAwait(false))!);
    }

    private Task<IReadOnlyList<ExerciseSet>> ReadAsync(ExerciseSnapshot exercise)
    {
        return _store.Sessions().Progress.ReadExerciseAsync(exercise, Cancel);
    }

    private async Task<Guid> StartWithSetAsync(Guid exerciseId)
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        _ = await sessions.AddActivityAsync(sessionId, activityId, exerciseId, Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(150m, 1), Cancel).ConfigureAwait(false)).Outcome);
        return sessionId;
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
