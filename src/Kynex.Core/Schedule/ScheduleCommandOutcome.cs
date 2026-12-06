namespace Kynex.Core.Schedule;

/// <summary>The outcome of a schedule command.</summary>
public enum ScheduleCommandOutcome
{
    /// <summary>The store committed the change, or the change was already in place.</summary>
    Applied = 0,

    /// <summary>The schedule has no assignment with the given identifier. Nothing changed.</summary>
    UnknownAssignment = 1,

    /// <summary>The schedule already has an assignment with the given identifier. Nothing changed.</summary>
    DuplicateIdentifier = 2,

    /// <summary>The routine is already planned on the weekday. Nothing changed.</summary>
    DuplicateAssignment = 3,

    /// <summary>The weekday of the date is not the weekday of the assignment. Nothing changed.</summary>
    WrongWeekday = 4,

    /// <summary>The reminder time is not a whole minute. Nothing changed.</summary>
    InvalidTime = 5,

    /// <summary>The store has no routine with the given identifier. Nothing changed.</summary>
    UnknownRoutine = 6,

    /// <summary>The store could not save the change. Nothing changed, and the store reported the failure.</summary>
    StoreFailed = 7,
}
