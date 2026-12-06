namespace Kynex.Core.Schedule;

/// <summary>What Kynex decided for a due reminder. The decision is stored once for each occurrence (AC-023).</summary>
public enum ReminderDecisionKind
{
    /// <summary>Kynex decided to show the reminder.</summary>
    Shown = 0,

    /// <summary>The user blocked the notifications, so Kynex shows nothing.</summary>
    Blocked = 1,

    /// <summary>A workout was active or paused, so Kynex shows nothing.</summary>
    WorkoutOpen = 2,

    /// <summary>A completed workout started on the date of the occurrence, so Kynex shows nothing.</summary>
    Completed = 3,

    /// <summary>The reminder came after the late tolerance, so Kynex dropped it. The log records this loss.</summary>
    TooLate = 4,

    /// <summary>
    /// An edit armed a reminder whose time had passed already, for example a new time earlier today. It was never
    /// armed, so Kynex shows nothing and the log records no loss.
    /// </summary>
    AlreadyPast = 5,
}
