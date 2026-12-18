namespace Kynex.App;

/// <summary>What the timers of the process show to the host outside the screens, for example in the workout notification.</summary>
public enum TimerKind
{
    /// <summary>No timer counts: nothing runs, or the workout is paused.</summary>
    None = 0,

    /// <summary>The lead-in of a timed set counts down.</summary>
    LeadIn = 1,

    /// <summary>The run of a timed set counts down to its target.</summary>
    Run = 2,

    /// <summary>A timed set is past its target and counts up until Stop.</summary>
    Overtime = 3,

    /// <summary>A rest counts down.</summary>
    Rest = 4,
}
