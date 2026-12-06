namespace Kynex.Core.Training;

/// <summary>
/// The outcome of a routine command. <see cref="NotFound"/> means that the routine of the command is missing. An
/// outcome that starts with Unknown means that another item that the command names is missing.
/// </summary>
public enum RoutineCommandOutcome
{
    /// <summary>The store committed the change.</summary>
    Applied = 0,

    /// <summary>The store has no routine with the given identifier. Nothing changed.</summary>
    NotFound = 1,

    /// <summary>The routine has no activity with the given identifier. Nothing changed.</summary>
    UnknownActivity = 2,

    /// <summary>A routine or an activity with the given identifier already exists. Nothing changed.</summary>
    DuplicateIdentifier = 3,

    /// <summary>The measurement form of a target is not the form of its activity, or the activity is a cardio activity, which has no targets or rest. Nothing changed.</summary>
    FormMismatch = 4,

    /// <summary>The position is outside the activities of the routine. Nothing changed.</summary>
    InvalidPosition = 5,

    /// <summary>The catalog has no exercise with the given identifier. Nothing changed.</summary>
    UnknownExercise = 6,

    /// <summary>The user archived the exercise, so it cannot start a new activity. Nothing changed.</summary>
    ArchivedExercise = 7,

    /// <summary>The store could not save the change. Nothing changed, and the store reported the failure.</summary>
    StoreFailed = 8,

    /// <summary>The store has no workout session with the given identifier. Nothing changed.</summary>
    UnknownSession = 9,

    /// <summary>The state of the workout session does not allow the command. Only a completed session becomes a routine. Nothing changed.</summary>
    InvalidState = 10,

    /// <summary>The weekly schedule plans the routine on a weekday, so the routine stays. Nothing changed.</summary>
    Scheduled = 11,
}
