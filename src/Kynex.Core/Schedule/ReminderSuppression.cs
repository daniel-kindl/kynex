namespace Kynex.Core.Schedule;

/// <summary>Why a due reminder stays silent (AC-023).</summary>
public enum ReminderSuppression
{
    /// <summary>Nothing suppresses the reminder. Kynex shows it.</summary>
    None = 0,

    /// <summary>A workout is active or paused. A reminder never interrupts a workout.</summary>
    WorkoutOpen = 1,

    /// <summary>A completed workout started on the date of the occurrence, so the planned occurrence is complete.</summary>
    Completed = 2,

    /// <summary>The time of the reminder passed more than the late tolerance ago, so the reminder is dropped.</summary>
    TooLate = 3,
}
