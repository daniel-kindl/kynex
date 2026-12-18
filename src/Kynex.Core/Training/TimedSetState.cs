namespace Kynex.Core.Training;

/// <summary>The state of the timer of a timed set.</summary>
public enum TimedSetState
{
    /// <summary>No timer runs. The set waits for Start.</summary>
    Idle = 0,

    /// <summary>The lead-in counts down before the run.</summary>
    LeadIn = 1,

    /// <summary>The run counts down to the target.</summary>
    Running = 2,

    /// <summary>The run is past the target and counts up, until Stop.</summary>
    Overtime = 3,

    /// <summary>The lead-in or the run is frozen. <see cref="TimedSetTimer.Phase"/> says which one.</summary>
    Paused = 4,

    /// <summary>The set ended. <see cref="TimedSetTimer.Result"/> has its time until the timer is reset.</summary>
    Done = 5,
}
