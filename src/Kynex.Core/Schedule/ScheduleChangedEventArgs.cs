using System;

namespace Kynex.Core.Schedule;

/// <summary>
/// Tells which reminders a committed change of the schedule armed, and when the user made the change. A reminder is
/// armed when the change can make a reminder for a future time exist: a new time, a new weekday, a skip that is taken
/// back, or the reminders turned on. The reminder check uses it so that an edit never alerts for a time that passed
/// before the edit, and an unrelated edit does not touch a reminder that is still pending.
/// </summary>
/// <param name="changedAt">The instant of the change, on the wall clock, taken before the store wrote it.</param>
/// <param name="armedAssignmentId">The assignment whose reminder the change armed, or null when the change armed none.</param>
/// <param name="armsAll">True when the change armed the reminders of each assignment: the user turned the reminders on.</param>
public sealed class ScheduleChangedEventArgs(DateTimeOffset changedAt, Guid? armedAssignmentId = null, bool armsAll = false) : EventArgs
{
    /// <summary>Gets the instant of the change, on the wall clock.</summary>
    public DateTimeOffset ChangedAt { get; } = changedAt;

    /// <summary>Gets the assignment whose reminder the change armed, or null when the change armed none.</summary>
    public Guid? ArmedAssignmentId { get; } = armedAssignmentId;

    /// <summary>Gets a value indicating whether the change armed the reminders of each assignment.</summary>
    public bool ArmsAll { get; } = armsAll;
}
