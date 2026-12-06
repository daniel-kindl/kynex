namespace Kynex.Core.Schedule;

/// <summary>What the platform did with the request for the next alarm.</summary>
public enum ReminderScheduleOutcome
{
    /// <summary>There is no next reminder. The platform has no alarm of Kynex.</summary>
    None = 0,

    /// <summary>The platform set an exact alarm.</summary>
    Exact = 1,

    /// <summary>
    /// The platform set an inexact alarm, because the user has not allowed exact alarms. The reminder can come late.
    /// </summary>
    Inexact = 2,

    /// <summary>The platform refused the request. The next reminder does not show until a later check sets an alarm.</summary>
    Rejected = 3,
}
