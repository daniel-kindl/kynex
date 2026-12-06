using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Training;

/// <summary>
/// The commands that read and change routines. A command reports <see cref="RoutineCommandOutcome.Applied"/>
/// only after the store committed the change. A routine command never changes a workout session.
/// </summary>
public sealed class RoutineCommands
{
    private const string CREATE_ROUTINE = "create-routine";
    private const string LIST = "list-routines";
    private const string RENAME_ROUTINE = "rename-routine";
    private const string ADD_ROUTINE_ACTIVITY = "add-routine-activity";
    private const string ADD_ROUTINE_CARDIO = "add-routine-cardio";
    private const string REMOVE_ROUTINE_ACTIVITY = "remove-routine-activity";
    private const string MOVE_ROUTINE_ACTIVITY = "move-routine-activity";
    private const string SET_TARGETS = "set-targets";
    private const string SET_ACTIVITY_REST = "set-routine-activity-rest";
    private const string SAVE_SESSION_AS_ROUTINE = "save-session-as-routine";
    private const string DELETE_ROUTINE = "delete-routine";

    private readonly IWorkoutSessionRepository _repository;

    /// <summary>Creates the commands.</summary>
    /// <param name="repository">The store of workout sessions, routines and custom exercises.</param>
    public RoutineCommands(IWorkoutSessionRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        _repository = repository;
    }

    /// <summary>Creates an empty routine.</summary>
    /// <param name="routineId">The stable identifier of the new routine.</param>
    /// <param name="name">The name of the routine.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    public Task<RoutineCommandResult> CreateAsync(Guid routineId, string name, CancellationToken cancellationToken)
    {
        Routine routine = Routine.Create(routineId, name);
        return RunAsync(
            CREATE_ROUTINE,
            unit =>
            {
                if (unit.FindRoutine(routineId) is not null)
                {
                    return new RoutineCommandResult(RoutineCommandOutcome.DuplicateIdentifier, Routine: null);
                }

                unit.SaveRoutine(routine);
                return new RoutineCommandResult(RoutineCommandOutcome.Applied, routine);
            },
            cancellationToken);
    }

    /// <summary>
    /// Saves a completed workout session as a new routine. The routine gets the activities of the session in order,
    /// with new identifiers. A strength activity has the values of its recorded sets as targets. A cardio activity has its
    /// cardio type and no values. The session does not change, and a routine that the session started from does not change.
    /// </summary>
    /// <param name="sessionId">The completed session.</param>
    /// <param name="routineId">The stable identifier of the new routine.</param>
    /// <param name="name">The name of the new routine.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    public Task<RoutineCommandResult> SaveSessionAsRoutineAsync(Guid sessionId, Guid routineId, string name, CancellationToken cancellationToken)
    {
        Routine routine = Routine.Create(routineId, name);
        return RunAsync(
            SAVE_SESSION_AS_ROUTINE,
            unit =>
            {
                WorkoutSession? session = unit.Find(sessionId);
                if (session is null)
                {
                    return new RoutineCommandResult(RoutineCommandOutcome.UnknownSession, Routine: null);
                }

                if (session.State != WorkoutSessionState.Completed)
                {
                    return new RoutineCommandResult(RoutineCommandOutcome.InvalidState, Routine: null);
                }

                if (unit.FindRoutine(routineId) is not null)
                {
                    return new RoutineCommandResult(RoutineCommandOutcome.DuplicateIdentifier, Routine: null);
                }

                foreach (SessionActivity activity in session.Activities)
                {
                    RoutineChange change = activity.IsCardio
                        ? routine.AddCardioActivity(Guid.CreateVersion7(), activity.Cardio.Type)
                        : routine.AddActivity(Guid.CreateVersion7(), activity.Exercise, activity.WorkingSetTargets());
                    if (change != RoutineChange.Applied)
                    {
                        throw new InvalidOperationException("A new routine refused an activity of its session: " + change + ".");
                    }
                }

                unit.SaveRoutine(routine);
                return new RoutineCommandResult(RoutineCommandOutcome.Applied, routine);
            },
            cancellationToken);
    }

    /// <summary>Renames a routine.</summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <param name="name">The new name.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    public Task<RoutineCommandResult> RenameAsync(Guid routineId, string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return ChangeAsync(
            RENAME_ROUTINE,
            routineId,
            routine =>
            {
                routine.Rename(name);
                return RoutineChange.Applied;
            },
            cancellationToken);
    }

    /// <summary>
    /// Adds an exercise as the last activity of a routine. The command reads the exercise from the catalog in the
    /// same transaction, and the activity keeps a snapshot of it.
    /// </summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="exerciseId">The identifier of a built-in or custom exercise.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<RoutineCommandResult> AddActivityAsync(Guid routineId, Guid activityId, Guid exerciseId, CancellationToken cancellationToken)
    {
        return RunAsync(
            ADD_ROUTINE_ACTIVITY,
            unit =>
            {
                Routine? routine = unit.FindRoutine(routineId);
                if (routine is null)
                {
                    return new RoutineCommandResult(RoutineCommandOutcome.NotFound, Routine: null);
                }

                ExerciseDefinition? exercise = BuiltInExercises.Find(exerciseId) ?? unit.FindCustomExercise(exerciseId);
                return exercise switch
                {
                    null => new RoutineCommandResult(RoutineCommandOutcome.UnknownExercise, routine),
                    { IsArchived: true } => new RoutineCommandResult(RoutineCommandOutcome.ArchivedExercise, routine),
                    _ => Apply(unit, routine, routine.AddActivity(activityId, exercise)),
                };
            },
            cancellationToken);
    }

    /// <summary>
    /// Adds a cardio activity as the last activity of a routine. It has the cardio type only. A workout from the routine
    /// gets a cardio activity with that type and no values.
    /// </summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="type">The kind of cardio.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The cardio type is not defined.</exception>
    public Task<RoutineCommandResult> AddCardioActivityAsync(Guid routineId, Guid activityId, CardioType type, CancellationToken cancellationToken)
    {
        return Enum.IsDefined(type)
            ? ChangeAsync(ADD_ROUTINE_CARDIO, routineId, routine => routine.AddCardioActivity(activityId, type), cancellationToken)
            : throw new ArgumentOutOfRangeException(nameof(type), type, "The cardio type is not defined.");
    }

    /// <summary>Removes an activity and its targets from a routine.</summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <param name="activityId">The activity to remove.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<RoutineCommandResult> RemoveActivityAsync(Guid routineId, Guid activityId, CancellationToken cancellationToken)
    {
        return ChangeAsync(REMOVE_ROUTINE_ACTIVITY, routineId, routine => routine.RemoveActivity(activityId), cancellationToken);
    }

    /// <summary>Moves an activity of a routine to a new position.</summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <param name="activityId">The activity to move.</param>
    /// <param name="position">The new zero-based position of the activity.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<RoutineCommandResult> MoveActivityAsync(Guid routineId, Guid activityId, int position, CancellationToken cancellationToken)
    {
        return ChangeAsync(MOVE_ROUTINE_ACTIVITY, routineId, routine => routine.MoveActivity(activityId, position), cancellationToken);
    }

    /// <summary>Replaces the targets of a routine activity.</summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <param name="activityId">The activity.</param>
    /// <param name="targets">The new targets, in order, in the measurement form of the activity.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<RoutineCommandResult> SetTargetsAsync(
        Guid routineId,
        Guid activityId,
        IReadOnlyList<SetMeasurement> targets,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(targets);
        return ChangeAsync(SET_TARGETS, routineId, routine => routine.SetTargets(activityId, targets), cancellationToken);
    }

    /// <summary>
    /// Sets the rest after each set of a routine activity. A workout from the routine uses it before the exercise and
    /// global defaults.
    /// </summary>
    /// <param name="routineId">The routine.</param>
    /// <param name="activityId">The routine activity.</param>
    /// <param name="rest">The rest, or null to use the exercise or global default.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The rest is not whole seconds from zero to one day.</exception>
    public Task<RoutineCommandResult> SetActivityRestAsync(Guid routineId, Guid activityId, TimeSpan? rest, CancellationToken cancellationToken)
    {
        RestTimer.RequireValidOrNone(rest, nameof(rest));

        return ChangeAsync(SET_ACTIVITY_REST, routineId, routine => routine.SetActivityRest(activityId, rest), cancellationToken);
    }

    /// <summary>
    /// Deletes a routine with its activities and targets. A workout that started from the routine does not change. The
    /// weekly schedule is separate from the routines, so the command refuses a routine that the schedule plans.
    /// </summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result. The routine of an applied result is the deleted routine.</returns>
    public Task<RoutineCommandResult> DeleteAsync(Guid routineId, CancellationToken cancellationToken)
    {
        return RunAsync(
            DELETE_ROUTINE,
            unit =>
            {
                Routine? routine = unit.FindRoutine(routineId);
                if (routine is null)
                {
                    return new RoutineCommandResult(RoutineCommandOutcome.NotFound, Routine: null);
                }

                if (unit.ReadSchedule().Assignments.Any(assignment => assignment.RoutineId == routineId))
                {
                    return new RoutineCommandResult(RoutineCommandOutcome.Scheduled, routine);
                }

                unit.DeleteRoutine(routineId);
                return new RoutineCommandResult(RoutineCommandOutcome.Applied, routine);
            },
            cancellationToken);
    }

    /// <summary>Reads a routine.</summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The routine, or null when the store has no such routine.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<Routine?> FindAsync(Guid routineId, CancellationToken cancellationToken)
    {
        return _repository.FindRoutineAsync(routineId, cancellationToken);
    }

    /// <summary>Reads each routine, in name order without regard to case.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The routines.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<Routine>> ListAsync(CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(LIST, static unit => unit.ListRoutines(), cancellationToken);
    }

    private static RoutineCommandResult Apply(IRoutineUnit unit, Routine routine, RoutineChange change)
    {
        if (change == RoutineChange.Applied)
        {
            unit.SaveRoutine(routine);
        }

        return new RoutineCommandResult(ToOutcome(change), routine);
    }

    private static RoutineCommandOutcome ToOutcome(RoutineChange change)
    {
        return change switch
        {
            RoutineChange.Applied => RoutineCommandOutcome.Applied,
            RoutineChange.UnknownActivity => RoutineCommandOutcome.UnknownActivity,
            RoutineChange.DuplicateIdentifier => RoutineCommandOutcome.DuplicateIdentifier,
            RoutineChange.FormMismatch => RoutineCommandOutcome.FormMismatch,
            RoutineChange.InvalidPosition => RoutineCommandOutcome.InvalidPosition,
            _ => throw new ArgumentOutOfRangeException(nameof(change), change, message: null),
        };
    }

    private Task<RoutineCommandResult> ChangeAsync(
        string operation,
        Guid routineId,
        Func<Routine, RoutineChange> change,
        CancellationToken cancellationToken)
    {
        return RunAsync(
            operation,
            unit => unit.FindRoutine(routineId) is { } routine
                ? Apply(unit, routine, change(routine))
                : new RoutineCommandResult(RoutineCommandOutcome.NotFound, Routine: null),
            cancellationToken);
    }

    private async Task<RoutineCommandResult> RunAsync(
        string operation,
        Func<IWorkoutSessionUnit, RoutineCommandResult> work,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _repository.UpdateAsync(operation, work, cancellationToken).ConfigureAwait(false);
        }
        catch (WorkoutStoreException)
        {
            return new RoutineCommandResult(RoutineCommandOutcome.StoreFailed, Routine: null);
        }
    }
}
