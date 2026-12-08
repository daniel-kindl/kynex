using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Kynex.Infrastructure.Benchmarks;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// The reads of Progress (AC-039): the workouts of a period with their heart rate, and the workouts of one exercise for
/// its records. Each read gives the same workouts and values as the full read, so the screen shows the same values.
/// </summary>
public sealed class ProgressReadStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly s_seedDate = DateOnly.FromDateTime(T0.UtcDateTime);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public ProgressReadStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task APeriodGivesTheWorkoutsThatStartInItWithTheValuesOfTheFullRead()
    {
        await SeedNewestAsync(12);
        DateTimeOffset since = PerfWorkload.Session(PerfWorkload.SessionCount - 5, s_seedDate).StartedAt!.Value;

        IReadOnlyList<WorkoutProgress> period = await _store.Sessions().Progress.ListAsync(since, Cancel);
        IReadOnlyList<WorkoutProgress> full = await _store.Sessions().Progress.ListAsync(Cancel);

        Assert.Equal(5, period.Count);
        WorkoutProgress[] expected = [.. full.Where(workout => workout.Session.StartedAt >= since)];
        Assert.Equal(expected.Select(static workout => workout.Session.Id), period.Select(static workout => workout.Session.Id));
        Assert.Equal(expected.Select(static workout => Values(workout.HeartRate)), period.Select(static workout => Values(workout.HeartRate)));
        Assert.Equal(expected.Select(static workout => workout.Current), period.Select(static workout => workout.Current));
    }

    [Fact]
    public async Task AnExerciseGivesEachWorkoutThatHasItAndNoOther()
    {
        await SeedNewestAsync(60);
        IReadOnlyList<WorkoutSession> all = await _store.Sessions().ListCompletedAsync(Cancel);
        ExerciseSnapshot exercise = all[0].Activities[0].Exercise!;
        ExerciseKey key = ExerciseKey.Of(exercise);

        IReadOnlyList<WorkoutSession> withExercise = await _store.Sessions().Progress.ListWithExerciseAsync(exercise, Cancel);

        Assert.InRange(withExercise.Count, 2, 59);
        Assert.Equal(
            all.Where(session => session.Activities.Any(activity => activity.Exercise is { } snapshot && ExerciseKey.Of(snapshot) == key)).Select(static session => session.Id),
            withExercise.Select(static session => session.Id));
        Assert.Equal(StrengthMetrics.Records(all, key), StrengthMetrics.Records(withExercise, key));
    }

    [Fact]
    public async Task AnExerciseWithNoIdentifierGivesTheWorkoutsOfItsName()
    {
        ExerciseSnapshot old = new(exerciseId: null, builtInKey: null, "Old lift", MeasurementForm.WeightAndReps);
        ExerciseSnapshot other = new(exerciseId: null, builtInKey: null, "Other lift", MeasurementForm.WeightAndReps);
        WorkoutSession first = Workout(T0.AddDays(-3), old);
        WorkoutSession second = Workout(T0.AddDays(-2), other);
        WorkoutSession third = Workout(T0.AddDays(-1), old);
        _ = await _store.Open().UpdateAsync("fixture", unit =>
        {
            unit.Save(first);
            unit.Save(second);
            unit.Save(third);
            return true;
        }, Cancel);

        IReadOnlyList<WorkoutSession> withOld = await _store.Sessions().Progress.ListWithExerciseAsync(old, Cancel);

        Assert.Equal([third.Id, first.Id], withOld.Select(static session => session.Id));
    }

    [Fact]
    public async Task EachReadIsOneReadThatStartsNoWriteTransaction()
    {
        CountingRepository counting = new(_store.Open());
        ProgressCommands progress = new WorkoutSessionCommands(counting, _clock).Progress;

        Assert.Empty(await progress.ListAsync(T0.AddDays(-28), Cancel));
        Assert.Empty(await progress.ListWithExerciseAsync(new ExerciseSnapshot(Guid.NewGuid(), builtInKey: null, "Lift", MeasurementForm.WeightAndReps), Cancel));

        Assert.Equal(0, counting.Updates);
        Assert.Equal(2, counting.Reads);
    }

    private static (TimeSpan Eligible, TimeSpan Covered, decimal? Average, int? Peak) Values(HeartRateSummary summary)
    {
        return (summary.Eligible, summary.Covered, summary.AverageBpm, summary.PeakBpm);
    }

    private static WorkoutSession Workout(DateTimeOffset start, ExerciseSnapshot exercise)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(start));
        Guid activity = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(activity, exercise, []));
        Assert.Equal(SessionChange.Applied, session.RecordSet(activity, new WorkingSet(Guid.NewGuid(), Measurements.Lift(100m, 5), start.AddMinutes(2))));
        Assert.Equal(SessionChange.Applied, session.Complete(start.AddMinutes(30)));
        return session;
    }

    private async Task SeedNewestAsync(int count)
    {
        _ = await _store.Open().UpdateAsync("fixture", unit =>
        {
            for (int number = PerfWorkload.SessionCount - count; number < PerfWorkload.SessionCount; number++)
            {
                unit.Save(PerfWorkload.Session(number, s_seedDate));
                foreach (HeartRateEntry entry in PerfWorkload.Samples(number, s_seedDate))
                {
                    unit.AppendHeartRate(PerfWorkload.SessionId(number), entry);
                }
            }

            return true;
        }, Cancel).ConfigureAwait(false);
    }
}
