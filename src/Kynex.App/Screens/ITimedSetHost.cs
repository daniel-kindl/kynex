using System;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>What the timer of a timed set (R24) needs from the active workout that owns it.</summary>
internal interface ITimedSetHost
{
    /// <summary>Gets the current activity when it is a strength exercise measured in time, else null.</summary>
    Guid? TimedActivityId { get; }

    /// <summary>Gets the exercise of the current activity, or null for an exercise that has no id.</summary>
    Guid? SelectedExerciseId { get; }

    /// <summary>Gets the number of the set that the user logs next.</summary>
    int NextSetNumber { get; }

    /// <summary>Gets a value indicating whether a timer may start: the workout runs and the store does not write.</summary>
    bool CanStartTimed { get; }

    /// <summary>Gets a value indicating whether the workout is paused.</summary>
    bool IsWorkoutPaused { get; }

    /// <summary>Saves a set as Complete set does.</summary>
    /// <param name="activityId">The activity.</param>
    /// <param name="measurement">The values.</param>
    /// <returns>True when the store saved the set.</returns>
    Task<bool> RecordAsync(Guid activityId, SetMeasurement measurement);

    /// <summary>Shows an input problem at the inputs.</summary>
    /// <param name="text">The text.</param>
    void Reject(string text);

    /// <summary>Shows a status, or clears it when the text is null.</summary>
    /// <param name="text">The text, or null.</param>
    void Fail(string? text);

    /// <summary>Tells the host that the timer changed, so it locks the inputs and refreshes its commands.</summary>
    void TimerChanged();
}
