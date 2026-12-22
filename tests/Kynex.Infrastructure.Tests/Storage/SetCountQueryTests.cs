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

/// <summary>R11: the sets per muscle read the number of working sets of each strength exercise in the completed workouts.</summary>
public sealed class SetCountQueryTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    private readonly TestStore _store;

    public SetCountQueryTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task EachCompletedWorkoutGivesTheWorkingSetsOfEachExercise()
    {
        Guid custom = await Exercises.CreateAsync(_database, "Zercher squat", MeasurementForm.WeightAndReps);
        _ = await FinishedAsync(Bench, (40m, 10, true), (60m, 8, false), (60m, 7, false));
        _ = await FinishedAsync(Bench, (40m, 10, true));
        _clock.Advance(T0.AddDays(2) - _clock.GetUtcNow());
        Guid second = await FinishedAsync(custom, (80m, 5, false));

        IReadOnlyList<ActivitySetCount> counts = await ReadAsync();

        Assert.Equal([(T0, "bench-press", 2), (T0.AddDays(2), null, 1)], counts.Select(static count => (count.StartedAt, count.BuiltInKey, count.Sets)));
        TimeSpan? offset = (await _store.Sessions().FindAsync(second, Cancel))!.UtcOffset;
        Assert.Equal(offset, counts[1].UtcOffset);
    }

    [Fact]
    public async Task AnOpenADiscardedAndADeletedWorkoutDoNotCount()
    {
        Guid deleted = await FinishedAsync(Bench, (60m, 8, false));
        WorkoutSessionCommands sessions = _store.Sessions();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.DeleteAsync(deleted, Cancel)).Outcome);
        Guid discarded = await StartWithSetAsync(Bench);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.DiscardAsync(discarded, Cancel)).Outcome);
        _ = await StartWithSetAsync(Bench);

        Assert.Empty(await ReadAsync());
    }

    [Fact]
    public async Task AnActivityWithoutAnIdentifierFindsItsBuiltInExerciseByNameAndForm()
    {
        _ = await FinishedAsync(Bench, (60m, 8, false));
        _ = _database.Scalar("UPDATE session_activity SET exercise_id = NULL, builtin_key = NULL, exercise_name = 'bench PRESS'; SELECT 0;");
        Assert.Equal("bench-press", Assert.Single(await ReadAsync()).BuiltInKey);

        _ = _database.Scalar("UPDATE session_activity SET exercise_name = 'Zercher squat'; SELECT 0;");
        Assert.Null(Assert.Single(await ReadAsync()).BuiltInKey);
    }

    private static Guid Bench => BuiltInExercises.All.First(static exercise => string.Equals(exercise.BuiltInKey, "bench-press", StringComparison.Ordinal)).Id;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private Task<IReadOnlyList<ActivitySetCount>> ReadAsync()
    {
        return _store.Sessions().Progress.ReadSetCountsAsync(Cancel);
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
