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
/// The History rows (AC-024, AC-039): one read gives each finished workout with the same start, end, active time, offset
/// and size as the full workout, in the same order.
/// </summary>
public sealed class WorkoutSummaryStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly ExerciseSnapshot s_squat = ExerciseSnapshot.Of(BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "back-squat", StringComparison.Ordinal)));

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public WorkoutSummaryStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task EachFinishedWorkoutHasTheSummaryOfItsFullWorkoutInTheSameOrder()
    {
        SqliteWorkoutStore store = _store.Open();
        WorkoutSession paused = Workout(T0.AddDays(-3), offset: TimeSpan.FromHours(1), sets: 3, cardio: true, pause: true);
        WorkoutSession acrossMidnight = Workout(new DateTimeOffset(2026, 12, 3, 23, 30, 0, TimeSpan.Zero), offset: TimeSpan.FromHours(-5), sets: 1, cardio: false, pause: false);
        WorkoutSession empty = Workout(T0.AddDays(-1), offset: null, sets: 0, cardio: false, pause: false);
        WorkoutSession sameStartA = Workout(T0.AddDays(-2), offset: TimeSpan.Zero, sets: 2, cardio: false, pause: false);
        WorkoutSession sameStartB = Workout(T0.AddDays(-2), offset: TimeSpan.Zero, sets: 4, cardio: true, pause: false);
        WorkoutSession deleted = Workout(T0.AddDays(-4), offset: TimeSpan.Zero, sets: 2, cardio: false, pause: false);
        WorkoutSession open = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, open.Start(T0));
        WorkoutSession discarded = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, discarded.Start(T0.AddDays(-5)));
        Assert.Equal(SessionChange.Applied, discarded.Discard(T0.AddDays(-5).AddMinutes(10)));
        _ = await store.UpdateAsync("fixture", unit =>
        {
            foreach (WorkoutSession session in new[] { paused, acrossMidnight, empty, sameStartA, sameStartB, deleted, open, discarded })
            {
                unit.Save(session);
            }

            unit.Delete(new WorkoutTombstone(deleted.Id, deleted.Revision + 1, T0));
            return true;
        }, Cancel);

        IReadOnlyList<WorkoutSummary> summaries = await _store.Sessions().ListSummariesAsync(Cancel);
        IReadOnlyList<WorkoutSession> full = await _store.Sessions().ListCompletedAsync(Cancel);

        Assert.Equal(5, summaries.Count);
        Assert.Equal(full.Select(WorkoutSummary.Of), summaries);
    }

    [Fact]
    public async Task TheSummariesAreOneReadThatStartsNoWriteTransaction()
    {
        CountingRepository counting = new(_store.Open());

        Assert.Empty(await new WorkoutSessionCommands(counting, _clock).ListSummariesAsync(Cancel));

        Assert.Equal(0, counting.Updates);
        Assert.Equal(1, counting.Reads);
    }

    private static WorkoutSession Workout(DateTimeOffset start, TimeSpan? offset, int sets, bool cardio, bool pause)
    {
        WorkoutSession draft = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, draft.Start(start));
        if (sets > 0)
        {
            Guid activity = Guid.NewGuid();
            Assert.Equal(SessionChange.Applied, draft.AddActivity(activity, s_squat, []));
            for (int set = 0; set < sets; set++)
            {
                Assert.Equal(SessionChange.Applied, draft.RecordSet(activity, new WorkingSet(Guid.NewGuid(), Measurements.Lift(100m, 5), start.AddMinutes(2 + set))));
            }
        }

        if (cardio)
        {
            Assert.Equal(SessionChange.Applied, draft.AddCardioActivity(Guid.NewGuid(), CardioType.Running));
        }

        if (pause)
        {
            Assert.Equal(SessionChange.Applied, draft.Pause(start.AddMinutes(20)));
            Assert.Equal(SessionChange.Applied, draft.Resume(start.AddMinutes(27)));
        }

        Assert.Equal(SessionChange.Applied, draft.Complete(start.AddMinutes(70)));
        return WorkoutSession.Restore(draft.Id, draft.State, draft.ActivePeriods, draft.Activities, rest: null, new SessionMetadata(draft.Revision, Notes: null, offset));
    }
}
