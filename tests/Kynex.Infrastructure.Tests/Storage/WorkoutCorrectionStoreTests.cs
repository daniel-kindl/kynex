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
/// AC-011 (`IT`): a correction of a completed workout commits, survives a restart and changes only the rows that it
/// names. Before and after fixtures compare each row of each table.
/// </summary>
public sealed class WorkoutCorrectionStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 6, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan s_prague = TimeSpan.FromHours(1);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0) { Zone = TimeZoneInfo.CreateCustomTimeZone("Test/Prague", s_prague, "Prague", "Prague") };
    private readonly TestStore _store;

    public WorkoutCorrectionStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task ACorrectedSetChangesOnlyItsRowAndTheRevisionOfItsWorkout()
    {
        TwoWorkouts workouts = await TwoWorkoutsOnOneDayAsync();
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        SessionCommandResult result = await Corrections().CorrectSetAsync(workouts.Evening, workouts.SecondSet, Measurements.Lift(90m, 5), Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        string[] changes = StoreRows.Changes(before, StoreRows.Read(_database));
        Assert.Equal(4, changes.Length);
        Assert.Equal(2, changes.Count(change => change.Contains(" working_set: " + workouts.SecondSet, StringComparison.Ordinal)));
        Assert.Equal(2, changes.Count(change => change.Contains(" workout_session: " + workouts.Evening, StringComparison.Ordinal)));
        Assert.Contains(changes, change => change.StartsWith("+ workout_session: ", StringComparison.Ordinal) && change.Contains(" | 2 | ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ACorrectionOfOneWorkoutOfTheDayDoesNotChangeTheOtherWorkout()
    {
        TwoWorkouts workouts = await TwoWorkoutsOnOneDayAsync();
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        Assert.Equal(SessionCommandOutcome.Applied, (await Corrections().ReplaceNotesAsync(workouts.Morning, "Early session", Cancel)).Outcome);

        string[] changes = StoreRows.Changes(before, StoreRows.Read(_database));
        Assert.Equal(2, changes.Length);
        Assert.All(changes, change => Assert.Contains(" workout_session: " + workouts.Morning, change, StringComparison.Ordinal));
        Assert.Equal("Early session", (await _store.Sessions().FindAsync(workouts.Morning, Cancel))!.Notes);
        Assert.Null((await _store.Sessions().FindAsync(workouts.Evening, Cancel))!.Notes);
    }

    [Fact]
    public async Task EachKindOfCorrectionIsCommittedAndSurvivesARestart()
    {
        TwoWorkouts workouts = await TwoWorkoutsOnOneDayAsync();
        Guid evening = workouts.Evening;
        WorkoutSession original = (await _store.Sessions().FindAsync(evening, Cancel))!;
        DateTimeOffset start = original.StartedAt!.Value.ToOffset(s_prague).AddDays(-1);
        Guid benchActivity = Guid.NewGuid();
        Guid benchSet = Guid.NewGuid();
        Assert.True(Distance.TryFromMetres(5000, out Distance? distance));
        Assert.True(Resistance.TryFromLevel(3, out Resistance? resistance));
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(150, out HeartRateBpm? average));
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(170, out HeartRateBpm? peak));

        WorkoutCorrectionCommands corrections = Corrections();
        SessionCommandOutcome[] outcomes =
        [
            (await corrections.ReplaceNotesAsync(evening, "Felt strong", Cancel)).Outcome,
            (await corrections.AddActivityAsync(evening, benchActivity, TwoWorkouts.Bench, Cancel)).Outcome,
            (await corrections.AddSetAsync(evening, benchActivity, benchSet, Measurements.Lift(60m, 8), Cancel)).Outcome,
            (await corrections.RemoveSetAsync(evening, workouts.FirstSet, Cancel)).Outcome,
            (await corrections.MoveActivityAsync(evening, workouts.Run, 0, Cancel)).Outcome,
            (await corrections.RecordCardioAsync(evening, workouts.Run, distance, resistance, average, peak, Cancel)).Outcome,
            (await corrections.MoveTimesAsync(evening, start, start.AddMinutes(50), Cancel)).Outcome,
        ];

        Assert.All(outcomes, outcome => Assert.Equal(SessionCommandOutcome.Applied, outcome));
        WorkoutSession stored = (await new WorkoutSessionCommands(_store.Open(), _clock).FindAsync(evening, Cancel))!;
        Assert.Equal(8, stored.Revision);
        Assert.Equal("Felt strong", stored.Notes);
        Assert.Equal(WorkoutSessionState.Completed, stored.State);
        Assert.Equal([workouts.Run, workouts.SquatActivity, benchActivity], stored.Activities.Select(static activity => activity.Id));
        Assert.Equal([workouts.SecondSet], stored.Activities[1].Sets.Select(static set => set.Id));
        Assert.Equal(benchSet, Assert.Single(stored.Activities[2].Sets).Id);
        Assert.Equal(new CardioEntry(CardioType.Running, distance, resistance, average, peak), stored.Activities[0].Cardio);
        Assert.Equal(start, stored.StartedAt);
        Assert.Equal(start.AddMinutes(50), stored.EndedAt);
        Assert.Equal(s_prague, stored.UtcOffset);
    }

    [Fact]
    public async Task ACorrectionOfAnOpenWorkoutIsRefused()
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;

        SessionCommandResult result = await Corrections().ReplaceNotesAsync(sessionId, "Too early", Cancel);

        Assert.Equal(SessionCommandOutcome.InvalidState, result.Outcome);
        WorkoutSession stored = (await _store.Sessions().FindAsync(sessionId, Cancel))!;
        Assert.Null(stored.Notes);
        Assert.Equal(1, stored.Revision);
    }

    [Fact]
    public async Task AnAddedSetGetsTheEndOfTheWorkoutAsItsCompletionTime()
    {
        TwoWorkouts workouts = await TwoWorkoutsOnOneDayAsync();
        Guid setId = Guid.NewGuid();

        Assert.Equal(SessionCommandOutcome.Applied, (await Corrections().AddSetAsync(workouts.Evening, workouts.SquatActivity, setId, Measurements.Lift(80m, 3), Cancel)).Outcome);

        WorkoutSession stored = (await _store.Sessions().FindAsync(workouts.Evening, Cancel))!;
        WorkingSet set = stored.Activities.Single(activity => activity.Id == workouts.SquatActivity).Sets[^1];
        Assert.Equal(setId, set.Id);
        Assert.Equal(stored.EndedAt, set.CompletedAt);
        Assert.Null(stored.Rest);
    }

    [Fact]
    public async Task AnUnknownOrArchivedExerciseIsNotAdded()
    {
        TwoWorkouts workouts = await TwoWorkoutsOnOneDayAsync();
        Guid archived = await Exercises.CreateAsync(_database, "Old curl", MeasurementForm.WeightAndReps);
        Assert.Equal(CatalogCommandOutcome.Applied, (await _store.Catalog().ArchiveAsync(archived, Cancel)).Outcome);
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        Assert.Equal(SessionCommandOutcome.UnknownExercise, (await Corrections().AddActivityAsync(workouts.Evening, Guid.NewGuid(), Guid.NewGuid(), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.ArchivedExercise, (await Corrections().AddActivityAsync(workouts.Evening, Guid.NewGuid(), archived, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.NotFound, (await Corrections().AddCardioActivityAsync(Guid.NewGuid(), Guid.NewGuid(), CardioType.Walking, Cancel)).Outcome);
        Assert.Empty(StoreRows.Changes(before, StoreRows.Read(_database)));
    }

    [Fact]
    public async Task AFailedCorrectionChangesNothingAndTheStoreReportsItOnce()
    {
        TwoWorkouts workouts = await TwoWorkoutsOnOneDayAsync();
        _database.Execute("CREATE TRIGGER test_fail BEFORE UPDATE ON workout_session BEGIN SELECT RAISE(ABORT, 'test'); END;");
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        SessionCommandResult result = await Corrections().ReplaceNotesAsync(workouts.Evening, "Lost", Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        Assert.Empty(StoreRows.Changes(before, StoreRows.Read(_database)));
        LogEntry failure = Assert.Single(_logger.Entries);
        Assert.Contains(new KeyValuePair<string, object?>("Operation", "correct-notes"), failure.Fields);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private WorkoutCorrectionCommands Corrections()
    {
        return _store.Sessions().Corrections;
    }

    private Task<TwoWorkouts> TwoWorkoutsOnOneDayAsync()
    {
        return TwoWorkouts.CreateAsync(_store, _clock);
    }

}
