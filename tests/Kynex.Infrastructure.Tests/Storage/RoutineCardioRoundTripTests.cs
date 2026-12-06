using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class RoutineCardioRoundTripTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 6, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    private readonly TestStore _store;

    public RoutineCardioRoundTripTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AMixedWorkoutBecomesARoutineWithTheCardioTypesInTheSameOrder()
    {
        (WorkoutSession session, Guid[] ids) = await FinishedMixedWorkoutAsync();
        Guid routineId = Guid.NewGuid();

        RoutineCommandResult result = await _store.Routines().SaveSessionAsRoutineAsync(session.Id, routineId, "Leg day", Cancel);

        Assert.Equal(RoutineCommandOutcome.Applied, result.Outcome);
        Routine routine = (await _store.Routines().FindAsync(routineId, Cancel))!;
        Assert.Equal(3, routine.Activities.Count);
        Assert.Equal([CardioType.IndoorCycling, null, CardioType.Running], routine.Activities.Select(static activity => activity.CardioType));
        Assert.Equal("Back squat", routine.Activities[1].Exercise?.Name);
        Assert.Equal([Measurements.Lift(100m, 5)], routine.Activities[1].Targets);
        Assert.Empty(routine.Activities.Select(static activity => activity.Id).Intersect(ids));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ACardioActivityIsCopiedWithItsTypeAndNoValues()
    {
        (WorkoutSession session, _) = await FinishedMixedWorkoutAsync();

        RoutineCommandResult result = await _store.Routines().SaveSessionAsRoutineAsync(session.Id, Guid.NewGuid(), "Leg day", Cancel);

        Routine routine = result.Routine!;
        Assert.Equal(CardioType.IndoorCycling, routine.Activities[0].CardioType);
        Assert.Empty(routine.Activities[0].Targets);
        Assert.Null(routine.Activities[0].Rest);
        Assert.Equal(1, _database.Scalar($"SELECT count(*) FROM routine_cardio WHERE routine_id = '{routine.Id}' AND ordinal = 0 AND cardio_type = 'indoor-cycling';"));
    }

    [Fact]
    public async Task TheMixedRoutineStartsAWorkoutAndARepeatKeepsTheOrderAndTheCardioTypes()
    {
        (WorkoutSession session, _) = await FinishedMixedWorkoutAsync();
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await _store.Routines().SaveSessionAsRoutineAsync(session.Id, routineId, "Leg day", Cancel)).Outcome);
        WorkoutSessionCommands sessions = _store.Sessions();
        _clock.Advance(TimeSpan.FromDays(7));

        WorkoutSession fromRoutine = (await sessions.StartFromRoutineAsync(routineId, Cancel)).Session!;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(fromRoutine.Id, fromRoutine.Activities[1].Id, Guid.NewGuid(), Measurements.Lift(105m, 5), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(fromRoutine.Id, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromDays(7));
        WorkoutSession repeated = (await sessions.RepeatAsync(fromRoutine.Id, Cancel)).Session!;

        WorkoutSession stored = (await _store.Sessions().FindAsync(repeated.Id, Cancel))!;
        Assert.Equal([CardioType.IndoorCycling, null, CardioType.Running], stored.Activities.Select(static activity => activity.Cardio?.Type));
        Assert.Equal("Back squat", stored.Activities[1].ExerciseName);
        Assert.Equal([Measurements.Lift(105m, 5)], stored.Activities[1].Targets);
        Assert.Null(stored.Activities[0].Cardio!.Distance);
        Assert.Null(stored.Activities[2].CardioPeriod);
    }

    [Fact]
    public async Task EditingTheRoutineWithCardioLeavesTheWorkoutUnchanged()
    {
        (WorkoutSession session, _) = await FinishedMixedWorkoutAsync();
        Guid routineId = Guid.NewGuid();
        RoutineCommands routines = _store.Routines();
        Routine routine = (await routines.SaveSessionAsRoutineAsync(session.Id, routineId, "Leg day", Cancel)).Routine!;

        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.MoveActivityAsync(routineId, routine.Activities[0].Id, 2, Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.RemoveActivityAsync(routineId, routine.Activities[2].Id, Cancel)).Outcome);

        WorkoutSession stored = (await _store.Sessions().FindAsync(session.Id, Cancel))!;
        Assert.Equal(session.Activities.Select(static activity => activity.Id), stored.Activities.Select(static activity => activity.Id));
        Assert.Equal([CardioType.IndoorCycling, null, CardioType.Running], stored.Activities.Select(static activity => activity.Cardio?.Type));
        Assert.Equal(new CardioEntry(CardioType.IndoorCycling, Metres(10_000), Level(5)), stored.Activities[0].Cardio);
    }

    private static Distance Metres(int metres)
    {
        Assert.True(Distance.TryFromMetres(metres, out Distance? distance));
        return distance;
    }

    private static Resistance Level(int level)
    {
        Assert.True(Resistance.TryFromLevel(level, out Resistance? resistance));
        return resistance;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>Finishes a workout with a bike with values, a squat with one set, and a run, in this order.</summary>
    private async Task<(WorkoutSession Session, Guid[] ActivityIds)> FinishedMixedWorkoutAsync()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Guid squatExercise = BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "back-squat", StringComparison.Ordinal)).Id;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, ids[0], CardioType.IndoorCycling, Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, ids[1], squatExercise, Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, ids[2], CardioType.Running, Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordCardioAsync(sessionId, ids[0], Metres(10_000), Level(5), Cancel).ConfigureAwait(false)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(3));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, ids[1], Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel).ConfigureAwait(false)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(10));
        SessionCommandResult completed = await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, completed.Outcome);
        return (completed.Session!, ids);
    }
}
