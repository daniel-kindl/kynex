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
}
