namespace Kynex.Core.Training;

/// <summary>The lifecycle state of a workout session (R-002).</summary>
public enum WorkoutSessionState
{
    /// <summary>The session is prepared and has not started.</summary>
    Draft = 0,

    /// <summary>The session runs, and its time counts as active time.</summary>
    Active = 1,

    /// <summary>The session is stopped for a time. Paused time is not active time.</summary>
    Paused = 2,

    /// <summary>The user finished the session. It is part of the history.</summary>
    Completed = 3,

    /// <summary>The user discarded the session.</summary>
    Discarded = 4,
}
