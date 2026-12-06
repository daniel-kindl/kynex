namespace Kynex.Core.Schedule;

/// <summary>The result of a change to the weekly schedule.</summary>
public enum ScheduleChange
{
    /// <summary>The schedule applied the change, or the change was already in place.</summary>
    Applied = 0,

    /// <summary>The schedule has no assignment with the given identifier. The schedule did not change.</summary>
    UnknownAssignment = 1,

    /// <summary>The schedule already has an assignment with the given identifier. The schedule did not change.</summary>
    DuplicateIdentifier = 2,

    /// <summary>The routine is already planned on the weekday. The schedule did not change.</summary>
    DuplicateAssignment = 3,

    /// <summary>The weekday of the date is not the weekday of the assignment. The schedule did not change.</summary>
    WrongWeekday = 4,

    /// <summary>The reminder time is not a whole minute. The schedule did not change.</summary>
    InvalidTime = 5,
}
