using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class SaveAsRoutineTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AFinishedFreeWorkoutBecomesARoutineWithTheCompletedSetsAsTargets()
    {
        WorkoutSession session = await FinishedFreeWorkoutAsync();
        Guid routineId = Guid.NewGuid();

        RoutineCommandResult result = await Routines().SaveSessionAsRoutineAsync(session.Id, routineId, "Monday", Cancel);

        Assert.Equal(RoutineCommandOutcome.Applied, result.Outcome);
        Routine? routine = await Routines().FindAsync(routineId, Cancel);
        Assert.NotNull(routine);
        Assert.Equal("Monday", routine.Name);
        Assert.Equal(session.Activities.Select(static activity => activity.Exercise), routine.Activities.Select(static activity => activity.Exercise));
        Assert.Equal([Measurements.Lift(60m, 10), Measurements.Lift(70m, 8), Measurements.Lift(75m, 6)], routine.Activities[0].Targets);
        Assert.Equal([Measurements.Of(MeasurementForm.Duration, kilograms: null, repetitions: null, seconds: 45)], routine.Activities[1].Targets);
        Assert.Empty(routine.Activities[2].Targets);
        Assert.Empty(routine.Activities.Select(static activity => activity.Id).Intersect(session.Activities.Select(static activity => activity.Id)));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task TheNewRoutineStartsAWorkoutWithTheSameOrderAndTargets()
    {
        WorkoutSession session = await FinishedFreeWorkoutAsync();
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await Routines().SaveSessionAsRoutineAsync(session.Id, routineId, "Monday", Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromDays(7));

        SessionCommandResult started = await Sessions().StartFromRoutineAsync(routineId, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, started.Outcome);
        WorkoutSession? reopened = await Sessions().FindAsync(started.Session!.Id, Cancel);
        Assert.NotNull(reopened);
        Assert.Equal(session.Activities.Select(static activity => activity.ExerciseName), reopened.Activities.Select(static activity => activity.ExerciseName), StringComparer.Ordinal);
        Assert.Equal(session.Activities[0].Sets.Select(static set => set.Measurement), reopened.Activities[0].Targets);
        Assert.Equal(session.Activities[1].Sets.Select(static set => set.Measurement), reopened.Activities[1].Targets);
        Assert.Empty(reopened.Activities[2].Targets);
    }

    [Fact]
    public async Task SavingAndEditingTheRoutineLeaveTheOriginalWorkoutUnchanged()
    {
        WorkoutSession session = await FinishedFreeWorkoutAsync();
        Guid routineId = Guid.NewGuid();
        RoutineCommands routines = Routines();
        Routine routine = (await routines.SaveSessionAsRoutineAsync(session.Id, routineId, "Monday", Cancel)).Routine!;

        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.RenameAsync(routineId, "Tuesday", Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, routine.Activities[0].Id, [Measurements.Lift(100m, 1)], Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.MoveActivityAsync(routineId, routine.Activities[0].Id, 2, Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.RemoveActivityAsync(routineId, routine.Activities[1].Id, Cancel)).Outcome);

        WorkoutSession? stored = await Sessions().FindAsync(session.Id, Cancel);
        Assert.NotNull(stored);
        Assert.Equal(WorkoutSessionState.Completed, stored.State);
        Assert.Equal(session.ActivePeriods, stored.ActivePeriods);
        Assert.Equal(session.Activities.Select(static activity => activity.Id), stored.Activities.Select(static activity => activity.Id));
        for (int index = 0; index < session.Activities.Count; index++)
        {
            Assert.Equal(session.Activities[index].Sets, stored.Activities[index].Sets);
            Assert.Empty(stored.Activities[index].Targets);
        }
    }

    [Fact]
    public async Task AWorkoutFromARoutineBecomesANewRoutineAndTheSourceRoutineStays()
    {
        RoutineCommands routines = Routines();
        Guid sourceId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.CreateAsync(sourceId, "Push day", Cancel)).Outcome);
        Guid source = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.AddActivityAsync(sourceId, source, await Exercises.CreateAsync(_database, "Bench press", MeasurementForm.WeightAndReps), Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(sourceId, source, [Measurements.Lift(80m, 8)], Cancel)).Outcome);
        WorkoutSessionCommands sessions = Sessions();
        WorkoutSession session = (await sessions.StartFromRoutineAsync(sourceId, Cancel)).Session!;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(session.Id, session.Activities[0].Id, Guid.NewGuid(), Measurements.Lift(85m, 6), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(session.Id, Cancel)).Outcome);
        Guid newId = Guid.NewGuid();

        RoutineCommandResult result = await routines.SaveSessionAsRoutineAsync(session.Id, newId, "Push day, heavier", Cancel);

        Assert.Equal(RoutineCommandOutcome.Applied, result.Outcome);
        Assert.Equal([Measurements.Lift(85m, 6)], (await Routines().FindAsync(newId, Cancel))!.Activities.Single().Targets);
        Routine? sourceRoutine = await Routines().FindAsync(sourceId, Cancel);
        Assert.Equal("Push day", sourceRoutine!.Name);
        Assert.Equal([Measurements.Lift(80m, 8)], sourceRoutine.Activities.Single().Targets);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Active)]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Discarded)]
    public async Task OnlyACompletedWorkoutBecomesARoutine(WorkoutSessionState state)
    {
        WorkoutSessionCommands sessions = Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;
        SessionCommandResult moved = state switch
        {
            WorkoutSessionState.Paused => await sessions.PauseAsync(sessionId, Cancel),
            WorkoutSessionState.Discarded => await sessions.DiscardAsync(sessionId, Cancel),
            WorkoutSessionState.Active => new SessionCommandResult(SessionCommandOutcome.Applied, Session: null),
            WorkoutSessionState.Draft or WorkoutSessionState.Completed => throw new ArgumentOutOfRangeException(nameof(state)),
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };
        Assert.Equal(SessionCommandOutcome.Applied, moved.Outcome);

        RoutineCommandResult result = await Routines().SaveSessionAsRoutineAsync(sessionId, Guid.NewGuid(), "Monday", Cancel);

        Assert.Equal(RoutineCommandOutcome.InvalidState, result.Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM routine"));
    }

    [Fact]
    public async Task AnUnknownWorkoutOrAnExistingRoutineIdIsRejected()
    {
        WorkoutSession session = await FinishedFreeWorkoutAsync();
        RoutineCommands routines = Routines();
        Guid existing = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.CreateAsync(existing, "Legs", Cancel)).Outcome);

        RoutineCommandResult unknown = await routines.SaveSessionAsRoutineAsync(Guid.NewGuid(), Guid.NewGuid(), "Monday", Cancel);
        RoutineCommandResult duplicate = await routines.SaveSessionAsRoutineAsync(session.Id, existing, "Monday", Cancel);

        Assert.Equal(RoutineCommandOutcome.UnknownSession, unknown.Outcome);
        Assert.Equal(RoutineCommandOutcome.DuplicateIdentifier, duplicate.Outcome);
        Assert.Equal("Legs", (await Routines().FindAsync(existing, Cancel))!.Name);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM routine"));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>A completed free workout: a lift with three sets, a hold with one set, and a row with no sets.</summary>
    private async Task<WorkoutSession> FinishedFreeWorkoutAsync()
    {
        WorkoutSessionCommands sessions = Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid squat = await AddAsync(sessions, sessionId, "Squat", MeasurementForm.WeightAndReps).ConfigureAwait(false);
        Guid plank = await AddAsync(sessions, sessionId, "Plank", MeasurementForm.Duration).ConfigureAwait(false);
        _ = await AddAsync(sessions, sessionId, "Row", MeasurementForm.WeightAndReps).ConfigureAwait(false);
        foreach ((decimal weight, int reps) in new[] { (60m, 10), (70m, 8), (75m, 6) })
        {
            _clock.Advance(TimeSpan.FromMinutes(3));
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, squat, Guid.NewGuid(), Measurements.Lift(weight, reps), Cancel).ConfigureAwait(false)).Outcome);
        }

        SetMeasurement hold = Measurements.Of(MeasurementForm.Duration, kilograms: null, repetitions: null, seconds: 45);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, plank, Guid.NewGuid(), hold, Cancel).ConfigureAwait(false)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(10));
        SessionCommandResult completed = await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, completed.Outcome);
        return completed.Session!;
    }

    private async Task<Guid> AddAsync(WorkoutSessionCommands sessions, Guid sessionId, string name, MeasurementForm form)
    {
        Guid activityId = Guid.NewGuid();
        Guid exerciseId = await Exercises.CreateAsync(_database, name, form).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, exerciseId, Cancel).ConfigureAwait(false)).Outcome);
        return activityId;
    }

    private WorkoutSessionCommands Sessions()
    {
        return new WorkoutSessionCommands(SqliteWorkoutStore.Open(_database.Path, _logger), _clock);
    }

    private RoutineCommands Routines()
    {
        return new RoutineCommands(SqliteWorkoutStore.Open(_database.Path, _logger));
    }
}
