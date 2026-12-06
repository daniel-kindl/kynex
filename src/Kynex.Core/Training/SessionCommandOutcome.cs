namespace Kynex.Core.Training;

/// <summary>
/// The outcome of a session command. <see cref="NotFound"/> means that the session of the command is missing. An
/// outcome that starts with Unknown means that another item that the command names is missing.
/// </summary>
public enum SessionCommandOutcome
{
    /// <summary>The store committed the change durably.</summary>
    Applied = 0,

    /// <summary>A session is already active or paused. The command returns that session and changes nothing.</summary>
    AlreadyOpen = 1,

    /// <summary>The store has no session with the given identifier.</summary>
    NotFound = 2,

    /// <summary>The state of the session does not allow the command. Nothing changed.</summary>
    InvalidState = 3,

    /// <summary>The session has no activity with the given identifier. Nothing changed.</summary>
    UnknownActivity = 4,

    /// <summary>The store could not save the change. Nothing changed, and the store reported the failure.</summary>
    StoreFailed = 5,

    /// <summary>The session already has an activity or a set with the given identifier, for example after a retry. Nothing changed.</summary>
    DuplicateIdentifier = 6,

    /// <summary>The measurement form of the set is not the form of its activity. Nothing changed.</summary>
    FormMismatch = 7,

    /// <summary>The catalog has no exercise with the given identifier. Nothing changed.</summary>
    UnknownExercise = 8,

    /// <summary>The user archived the exercise, so it cannot start a new activity. Nothing changed.</summary>
    ArchivedExercise = 9,

    /// <summary>The position is outside the activities of the session. Nothing changed.</summary>
    InvalidPosition = 10,

    /// <summary>The session has no set with the given identifier. Nothing changed.</summary>
    UnknownSet = 11,

    /// <summary>The store has no routine with the given identifier. Nothing changed.</summary>
    UnknownRoutine = 12,

    /// <summary>The cardio activity is not in a state that allows the command: it already started, it did not start, or it stopped.</summary>
    InvalidActivityState = 13,

    /// <summary>The session has no rest timer.</summary>
    NoRest = 14,

    /// <summary>The corrected times are not valid. Nothing changed.</summary>
    InvalidTime = 15,

    /// <summary>The notes are too long. Nothing changed.</summary>
    NotesTooLong = 16,
}
