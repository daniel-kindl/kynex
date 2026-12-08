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
/// The reads of Progress (AC-039): the workouts of a period with their heart rate, and the records of one exercise. Each
/// read gives the same workouts, values and records as the full read, so the screen shows the same values.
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
    public async Task TheRecordsOfAnExerciseAreTheRecordsOfAllItsCompletedWorkouts()
    {
        await SeedNewestAsync(60);
        ExerciseSnapshot exercise = (await _store.Sessions().ListCompletedAsync(Cancel))[0].Activities[0].Exercise!;
        ExerciseKey key = ExerciseKey.Of(exercise);
        DateTimeOffset tie = T0.AddDays(-1);
        WorkingSet warmUp = new(Guid.NewGuid(), Measurements.Lift(900m, 5), T0.AddDays(-3)) { IsWarmup = true };
        WorkingSet open = new(Guid.NewGuid(), Measurements.Lift(800m, 5), T0.AddMinutes(-5));
        WorkoutSession withWarmUp = Workout(T0.AddDays(-3).AddMinutes(-2), [(exercise, [warmUp])]);
        WorkoutSession unfinished = Workout(T0.AddMinutes(-10), [(exercise, [open])], complete: false);
        // Equal sets at the same time: the lower workout identifier, then the first activity, then the first set wins.
        WorkoutSession tieTwo = Workout(tie.AddMinutes(-2), [(exercise, [Equal(tie)])], id: new Guid(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2));
        WorkoutSession tieOne = Workout(tie.AddMinutes(-2), [(exercise, [Equal(tie), Equal(tie)]), (exercise, [Equal(tie)])], id: new Guid(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1));
        _ = await _store.Open().UpdateAsync("fixture", unit =>
        {
            unit.Save(withWarmUp);
            unit.Save(unfinished);
            unit.Save(tieOne);
            unit.Save(tieTwo);
            return true;
        }, Cancel);
        IReadOnlyList<WorkoutSession> all = await _store.Sessions().ListCompletedAsync(Cancel);

        IReadOnlyList<StrengthRecord> records = await _store.Sessions().Progress.ListRecordsAsync(exercise, Cancel);

        Assert.Equal(StrengthMetrics.Records(all, key), records);
        Assert.Contains(records, record => record.SetId == tieOne.Activities[0].Sets[0].Id);
        Assert.DoesNotContain(records, record => record.SetId == warmUp.Id || record.SetId == open.Id);
    }

    [Fact]
    public async Task AnExerciseWithNoIdentifierGivesTheRecordsOfItsName()
    {
        ExerciseSnapshot old = new(exerciseId: null, builtInKey: null, "Old lift", MeasurementForm.WeightAndReps);
        ExerciseSnapshot other = new(exerciseId: null, builtInKey: null, "Other lift", MeasurementForm.WeightAndReps);
        ExerciseSnapshot named = new(Guid.NewGuid(), builtInKey: null, "Old lift", MeasurementForm.WeightAndReps);
        // The other lifts come first, so each would win the tie if the read took it.
        WorkoutSession otherName = Workout(T0.AddDays(-5), [(other, [Lift(T0.AddDays(-5))])]);
        WorkoutSession sameNameWithIdentifier = Workout(T0.AddDays(-4), [(named, [Lift(T0.AddDays(-4))])]);
        WorkoutSession first = Workout(T0.AddDays(-3), [(old, [Lift(T0.AddDays(-3))])]);
        WorkoutSession third = Workout(T0.AddDays(-1), [(old, [Lift(T0.AddDays(-1))])]);
        _ = await _store.Open().UpdateAsync("fixture", unit =>
        {
            unit.Save(otherName);
            unit.Save(sameNameWithIdentifier);
            unit.Save(first);
            unit.Save(third);
            return true;
        }, Cancel);

        IReadOnlyList<StrengthRecord> records = await _store.Sessions().Progress.ListRecordsAsync(old, Cancel);

        Assert.Equal(first.Activities[0].Sets[0].Id, Assert.Single(records).SetId);
        Assert.Equal(StrengthMetrics.Records([first, third], ExerciseKey.Of(old)), records);
    }

    [Fact]
    public async Task EachReadIsOneReadThatStartsNoWriteTransaction()
    {
        CountingRepository counting = new(_store.Open());
        ProgressCommands progress = new WorkoutSessionCommands(counting, _clock).Progress;

        Assert.Empty(await progress.ListAsync(T0.AddDays(-28), Cancel));
        Assert.Empty(await progress.ListRecordsAsync(new ExerciseSnapshot(Guid.NewGuid(), builtInKey: null, "Lift", MeasurementForm.WeightAndReps), Cancel));

        Assert.Equal(0, counting.Updates);
        Assert.Equal(2, counting.Reads);
    }

    private static (TimeSpan Eligible, TimeSpan Covered, decimal? Average, int? Peak) Values(HeartRateSummary summary)
    {
        return (summary.Eligible, summary.Covered, summary.AverageBpm, summary.PeakBpm);
    }

    private static WorkoutSession Workout(DateTimeOffset start, IReadOnlyList<(ExerciseSnapshot Exercise, WorkingSet[] Sets)> activities, bool complete = true, Guid? id = null)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(id ?? Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(start));
        foreach ((ExerciseSnapshot exercise, WorkingSet[] sets) in activities)
        {
            Guid activity = Guid.NewGuid();
            Assert.Equal(SessionChange.Applied, session.AddActivity(activity, exercise, []));
            foreach (WorkingSet set in sets)
            {
                Assert.Equal(SessionChange.Applied, session.RecordSet(activity, set));
            }
        }

        if (complete)
        {
            Assert.Equal(SessionChange.Applied, session.Complete(start.AddMinutes(30)));
        }

        return session;
    }

    private static WorkingSet Lift(DateTimeOffset completed)
    {
        return new WorkingSet(Guid.NewGuid(), Measurements.Lift(100m, 5), completed.AddMinutes(2));
    }

    private static WorkingSet Equal(DateTimeOffset completed)
    {
        return new WorkingSet(Guid.NewGuid(), Measurements.Lift(700m, 5), completed);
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
