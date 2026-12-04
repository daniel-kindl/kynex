using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class RoutineStartTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    private readonly TestStore _store;

    public RoutineStartTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AWorkoutFromARoutineHasItsActivitiesInOrderWithTheirTargets()
    {
        Routine routine = await PushDayAsync();

        SessionCommandResult result = await _store.Sessions().StartFromRoutineAsync(routine.Id, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        WorkoutSession? reopened = await _store.Sessions().FindAsync(result.Session!.Id, Cancel);
        Assert.NotNull(reopened);
        Assert.Equal(WorkoutSessionState.Active, reopened.State);
        Assert.Equal(routine.Activities.Select(static activity => activity.Exercise), reopened.Activities.Select(static activity => activity.Exercise));
        Assert.Equal(routine.Activities[0].Targets, reopened.Activities[0].Targets);
        Assert.Equal(routine.Activities[1].Targets, reopened.Activities[1].Targets);
        Assert.All(reopened.Activities, static activity => Assert.Empty(activity.Sets));
        Assert.Empty(reopened.Activities.Select(static activity => activity.Id).Intersect(routine.Activities.Select(static activity => activity.Id)));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task AFreeWorkoutStillStartsEmpty()
    {
        _ = await PushDayAsync();

        SessionCommandResult result = await _store.Sessions().StartAsync(Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Empty((await _store.Sessions().FindAsync(result.Session!.Id, Cancel))!.Activities);
    }

    [Fact]
    public async Task ARoutineStartsAgainAfterTheFirstWorkoutIsCompleted()
    {
        Routine routine = await PushDayAsync();
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid first = (await sessions.StartFromRoutineAsync(routine.Id, Cancel)).Session!.Id;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(first, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromDays(2));

        SessionCommandResult second = await sessions.StartFromRoutineAsync(routine.Id, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, second.Outcome);
        Assert.NotEqual(first, second.Session!.Id);
        Assert.Equal(4, _database.Scalar("SELECT count(*) FROM session_activity"));
    }

    [Fact]
    public async Task AStartFromARoutineReturnsTheOpenSession()
    {
        Routine routine = await PushDayAsync();
        Guid open = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;

        SessionCommandResult result = await _store.Sessions().StartFromRoutineAsync(routine.Id, Cancel);

        Assert.Equal(SessionCommandOutcome.AlreadyOpen, result.Outcome);
        Assert.Equal(open, result.Session!.Id);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM workout_session"));
    }

    [Fact]
    public async Task AStartFromAnUnknownRoutineReportsUnknownRoutine()
    {
        SessionCommandResult result = await _store.Sessions().StartFromRoutineAsync(Guid.NewGuid(), Cancel);

        Assert.Equal(SessionCommandOutcome.UnknownRoutine, result.Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM workout_session"));
    }

    [Fact]
    public async Task ARoutineWithAnArchivedExerciseStillStarts()
    {
        Routine routine = await PushDayAsync();
        Guid archived = routine.Activities[0].Exercise.ExerciseId!.Value;
        Assert.Equal(CatalogCommandOutcome.Applied, (await new ExerciseCatalogCommands(_store.Open()).ArchiveAsync(archived, Cancel)).Outcome);

        SessionCommandResult result = await _store.Sessions().StartFromRoutineAsync(routine.Id, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(routine.Activities[0].Exercise, result.Session!.Activities[0].Exercise);
    }

    [Fact]
    public async Task ASetMayDifferFromItsTargetAndTheTargetStays()
    {
        Routine routine = await PushDayAsync();
        WorkoutSessionCommands sessions = _store.Sessions();
        WorkoutSession session = (await sessions.StartFromRoutineAsync(routine.Id, Cancel)).Session!;
        Guid bench = session.Activities[0].Id;

        SessionCommandResult result = await sessions.RecordSetAsync(session.Id, bench, Guid.NewGuid(), Measurements.Lift(77.5m, 10), Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        SessionActivity reopened = (await _store.Sessions().FindAsync(session.Id, Cancel))!.Activities[0];
        Assert.Equal(Measurements.Lift(77.5m, 10), reopened.Sets.Single().Measurement);
        Assert.Equal(routine.Activities[0].Targets, reopened.Targets);
    }

    [Fact]
    public async Task ARecordedSetDoesNotRewriteTheTargets()
    {
        Routine routine = await PushDayAsync();
        WorkoutSessionCommands sessions = _store.Sessions();
        WorkoutSession session = (await sessions.StartFromRoutineAsync(routine.Id, Cancel)).Session!;
        _database.Execute("CREATE TRIGGER keep_targets BEFORE DELETE ON session_target BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        SessionCommandResult result = await sessions.RecordSetAsync(session.Id, session.Activities[0].Id, Guid.NewGuid(), Measurements.Lift(80m, 8), Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(3, _database.Scalar("SELECT count(*) FROM session_target"));
    }

    [Fact]
    public async Task ARemovedActivityTakesItsTargetsWithIt()
    {
        Routine routine = await PushDayAsync();
        WorkoutSessionCommands sessions = _store.Sessions();
        WorkoutSession session = (await sessions.StartFromRoutineAsync(routine.Id, Cancel)).Session!;

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RemoveActivityAsync(session.Id, session.Activities[0].Id, Cancel)).Outcome);

        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM session_target"));
        Assert.Equal(routine.Activities[1].Targets, (await _store.Sessions().FindAsync(session.Id, Cancel))!.Activities.Single().Targets);
    }

    [Fact]
    public async Task EditsOfTheWorkoutDoNotChangeTheRoutine()
    {
        Routine routine = await PushDayAsync();
        WorkoutSessionCommands sessions = _store.Sessions();
        WorkoutSession session = (await sessions.StartFromRoutineAsync(routine.Id, Cancel)).Session!;
        Guid bench = session.Activities[0].Id;
        Guid setId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(session.Id, bench, setId, Measurements.Lift(80m, 8), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CorrectSetAsync(session.Id, setId, Measurements.Lift(90m, 3), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.MoveActivityAsync(session.Id, bench, 1, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RemoveActivityAsync(session.Id, session.Activities[1].Id, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(session.Id, Cancel)).Outcome);

        Routine? stored = await _store.Routines().FindAsync(routine.Id, Cancel);

        AssertSameRoutine(routine, stored);
    }

    [Fact]
    public async Task EditsOfTheRoutineDoNotChangeTheWorkout()
    {
        Routine routine = await PushDayAsync();
        WorkoutSession session = (await _store.Sessions().StartFromRoutineAsync(routine.Id, Cancel)).Session!;
        RoutineCommands routines = _store.Routines();

        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.RenameAsync(routine.Id, "Upper body", Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routine.Id, routine.Activities[0].Id, [Measurements.Lift(100m, 1)], Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.MoveActivityAsync(routine.Id, routine.Activities[0].Id, 1, Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.RemoveActivityAsync(routine.Id, routine.Activities[1].Id, Cancel)).Outcome);

        WorkoutSession? stored = await _store.Sessions().FindAsync(session.Id, Cancel);
        Assert.NotNull(stored);
        Assert.Equal(session.Activities.Select(static activity => activity.Id), stored.Activities.Select(static activity => activity.Id));
        Assert.Equal(routine.Activities[0].Targets, stored.Activities[0].Targets);
        Assert.Equal(routine.Activities[1].Exercise, stored.Activities[1].Exercise);
    }

    [Fact]
    public async Task EditsOfTheRoutineDoNotChangeACompletedWorkout()
    {
        Routine routine = await PushDayAsync();
        WorkoutSessionCommands sessions = _store.Sessions();
        WorkoutSession started = (await sessions.StartFromRoutineAsync(routine.Id, Cancel)).Session!;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(started.Id, started.Activities[0].Id, Guid.NewGuid(), Measurements.Lift(80m, 8), Cancel)).Outcome);
        WorkoutSession completed = (await sessions.CompleteAsync(started.Id, Cancel)).Session!;
        RoutineCommands routines = _store.Routines();

        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.RenameAsync(routine.Id, "Upper body", Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routine.Id, routine.Activities[0].Id, [Measurements.Lift(100m, 1)], Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.MoveActivityAsync(routine.Id, routine.Activities[0].Id, 1, Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.RemoveActivityAsync(routine.Id, routine.Activities[1].Id, Cancel)).Outcome);

        WorkoutSession? stored = await _store.Sessions().FindAsync(completed.Id, Cancel);
        Assert.NotNull(stored);
        Assert.Equal(WorkoutSessionState.Completed, stored.State);
        Assert.Equal(completed.ActivePeriods, stored.ActivePeriods);
        Assert.Equal(completed.Activities.Select(static activity => activity.Id), stored.Activities.Select(static activity => activity.Id));
        for (int index = 0; index < completed.Activities.Count; index++)
        {
            Assert.Equal(completed.Activities[index].Exercise, stored.Activities[index].Exercise);
            Assert.Equal(completed.Activities[index].Targets, stored.Activities[index].Targets);
            Assert.Equal(completed.Activities[index].Sets, stored.Activities[index].Sets);
        }
    }

    [Fact]
    public async Task AMigrationFromSchemaSixKeepsTheActivitiesWithoutTargets()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(6)]);
        Guid sessionId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state) VALUES ('{sessionId}', 'completed');"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', '{T0.AddMinutes(30):O}');"
            + $"INSERT INTO session_activity (id, session_id, ordinal, exercise_name, measurement_form) VALUES ('{Guid.NewGuid()}', '{sessionId}', 0, 'Back squat', 'weight-and-reps');");

        WorkoutSession? session = await _store.Sessions().FindAsync(sessionId, Cancel);

        SessionActivity activity = Assert.Single(session!.Activities);
        Assert.Equal("Back squat", activity.ExerciseName);
        Assert.Empty(activity.Targets);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static void AssertSameRoutine(Routine expected, Routine? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.Activities.Select(static activity => activity.Id), actual.Activities.Select(static activity => activity.Id));
        for (int index = 0; index < expected.Activities.Count; index++)
        {
            Assert.Equal(expected.Activities[index].Exercise, actual.Activities[index].Exercise);
            Assert.Equal(expected.Activities[index].Targets, actual.Activities[index].Targets);
        }
    }

    private async Task<Routine> PushDayAsync()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.CreateAsync(routineId, "Push day", Cancel).ConfigureAwait(false)).Outcome);
        Guid bench = Guid.NewGuid();
        Guid dip = Guid.NewGuid();
        Guid benchExercise = await Exercises.CreateAsync(_database, "Bench press", MeasurementForm.WeightAndReps).ConfigureAwait(false);
        Guid dipExercise = await Exercises.CreateAsync(_database, "Dip", MeasurementForm.Bodyweight).ConfigureAwait(false);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.AddActivityAsync(routineId, bench, benchExercise, Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.AddActivityAsync(routineId, dip, dipExercise, Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, bench, [Measurements.Lift(80m, 8), Measurements.Lift(82.5m, 6)], Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, dip, [Measurements.Of(MeasurementForm.Bodyweight, kilograms: 10m, repetitions: 8, seconds: null)], Cancel).ConfigureAwait(false)).Outcome);
        return (await routines.FindAsync(routineId, Cancel).ConfigureAwait(false))!;
    }
}
