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

    /// <summary>Gets or sets a value indicating whether the next set is a warm-up set.</summary>
    bool IsWarmup { get; set; }

    /// <summary>Gets a value indicating whether the workout is open, active or paused.</summary>
    bool IsWorkoutOpen { get; }

    /// <summary>Tells whether the workout has an activity.</summary>
    /// <param name="activityId">The activity.</param>
    /// <returns>True when the activity is in the workout.</returns>
    bool HasActivity(Guid activityId);

    /// <summary>Locks the commands that change the workout while the store writes for the timer, or releases them.</summary>
    /// <param name="on">True to lock.</param>
    void SetWriting(bool on);

    /// <summary>Shows that the store saves the set, as Complete set does.</summary>
    /// <param name="setNumber">The number of the set.</param>
    void OnSaveStarted(int setNumber);

    /// <summary>Shows the outcome of the save and reads the workout again.</summary>
    /// <param name="outcome">The outcome.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    Task OnSaveFinishedAsync(SessionCommandOutcome outcome);

    /// <summary>Shows an input problem at the inputs.</summary>
    /// <param name="text">The text.</param>
    void Reject(string text);

    /// <summary>Shows a status, or clears it when the text is null.</summary>
    /// <param name="text">The text, or null.</param>
    void Fail(string? text);

    /// <summary>Tells the host that the timer changed, so it locks the inputs and refreshes its commands.</summary>
    void TimerChanged();
}
