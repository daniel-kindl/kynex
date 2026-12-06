namespace Kynex.Core.Schedule;

/// <summary>What the platform did with a request to show a reminder.</summary>
public enum ReminderShowOutcome
{
    /// <summary>The platform accepted the notification.</summary>
    Shown = 0,

    /// <summary>The user blocked the notifications of Kynex, so the platform did not show the reminder.</summary>
    Blocked = 1,

    /// <summary>The platform failed to show the reminder.</summary>
    Failed = 2,
}
