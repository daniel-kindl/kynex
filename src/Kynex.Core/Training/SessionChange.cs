namespace Kynex.Core.Training;

/// <summary>The result of a change to a workout session.</summary>
public enum SessionChange
{
    /// <summary>The session applied the change.</summary>
    Applied = 0,

    /// <summary>The current state of the session does not allow the change. The session did not change.</summary>
    InvalidState = 1,

    /// <summary>The session has no activity with the given identifier. The session did not change.</summary>
    UnknownActivity = 2,

    /// <summary>The session already has an activity or a set with the given identifier. The session did not change.</summary>
    DuplicateIdentifier = 3,

    /// <summary>The measurement form of the set is not the form of its activity. The session did not change.</summary>
    FormMismatch = 4,

    /// <summary>The position is outside the activities of the session. The session did not change.</summary>
    InvalidPosition = 5,

    /// <summary>The session has no set with the given identifier. The session did not change.</summary>
    UnknownSet = 6,

    /// <summary>The cardio activity is not in a state that allows the change: it already started, it did not start, or it stopped.</summary>
    InvalidActivityState = 7,

    /// <summary>The session has no rest timer.</summary>
    NoRest = 8,

    /// <summary>
    /// The corrected times are not valid: the end is not after the start, or not after the start of the last active
    /// period. The session did not change.
    /// </summary>
    InvalidTime = 9,

    /// <summary>The notes are longer than <see cref="WorkoutSession.MaxNotesLength"/>. The session did not change.</summary>
    NotesTooLong = 10,
}
