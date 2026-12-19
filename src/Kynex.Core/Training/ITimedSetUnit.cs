using System;

namespace Kynex.Core.Training;

/// <summary>The lead-in, the end mode and the marker of timed sets inside the transaction of a unit.</summary>
public interface ITimedSetUnit
{
    /// <summary>Reads the lead-in that the user set.</summary>
    /// <returns>The lead-in, or null when the user did not set one.</returns>
    TimeSpan? FindLeadIn();

    /// <summary>Writes the lead-in. The global rest default stays as it is.</summary>
    /// <param name="leadIn">The lead-in.</param>
    void SaveLeadIn(TimeSpan leadIn);

    /// <summary>Reads the setting Timer alerts.</summary>
    /// <returns>The setting, or null when the user did not set it or the store holds a value that it does not know.</returns>
    TimerAlertMode? FindTimerAlert();

    /// <summary>Saves the setting Timer alerts.</summary>
    /// <param name="mode">The setting.</param>
    void SaveTimerAlert(TimerAlertMode mode);

    /// <summary>Reads whether an exercise counts on past the target of a timed set.</summary>
    /// <param name="exerciseId">The built-in or custom exercise.</param>
    /// <returns>True when the exercise counts on. An exercise without a stored flag does not.</returns>
    bool FindExerciseOvertime(Guid exerciseId);

    /// <summary>Writes whether an exercise counts on past the target of a timed set.</summary>
    /// <param name="exerciseId">The built-in or custom exercise.</param>
    /// <param name="countsOn">True to count on past the target.</param>
    void SaveExerciseOvertime(Guid exerciseId, bool countsOn);

    /// <summary>Reads the marker of a session.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The marker, or null when the session has none.</returns>
    TimedSetMarker? FindTimedSetMarker(Guid sessionId);

    /// <summary>Writes the marker of a session. A session has at most one, so it replaces an older one.</summary>
    /// <param name="marker">The marker.</param>
    void SaveTimedSetMarker(TimedSetMarker marker);

    /// <summary>Removes the marker of a session, if it has one.</summary>
    /// <param name="sessionId">The session.</param>
    void DeleteTimedSetMarker(Guid sessionId);
}
