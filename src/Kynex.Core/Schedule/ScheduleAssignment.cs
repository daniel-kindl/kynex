using System;

namespace Kynex.Core.Schedule;

/// <summary>
/// A plan to train a routine on a weekday. It is optional, and it never creates a workout. The user can train at any
/// time and skip freely.
/// </summary>
/// <param name="Id">The stable identifier of the assignment.</param>
/// <param name="RoutineId">The routine. The routine is separate from the assignment, so a change to one never changes the other.</param>
/// <param name="Day">The weekday of the plan.</param>
/// <param name="ReminderTime">The local time of day of the reminder in whole minutes, or null when the assignment has no reminder.</param>
public sealed record ScheduleAssignment(Guid Id, Guid RoutineId, DayOfWeek Day, TimeOnly? ReminderTime);
