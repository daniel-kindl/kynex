using System;

namespace Kynex.Core.Schedule;

/// <summary>An assignment as the screens show it: the routine name, and the state of its next occurrence.</summary>
/// <param name="AssignmentId">The assignment.</param>
/// <param name="RoutineId">The routine.</param>
/// <param name="RoutineName">The current name of the routine.</param>
/// <param name="Day">The weekday of the plan.</param>
/// <param name="ReminderTime">The local time of day of the reminder, or null when the assignment has no reminder.</param>
/// <param name="NextDate">The local date of the next occurrence: today when today has the weekday, else the next such date.</param>
/// <param name="IsSkipped">True when the user skipped the next occurrence.</param>
/// <param name="IsDone">True when a completed workout started on the date of the next occurrence.</param>
public sealed record PlannedRoutine(
    Guid AssignmentId,
    Guid RoutineId,
    string RoutineName,
    DayOfWeek Day,
    TimeOnly? ReminderTime,
    DateOnly NextDate,
    bool IsSkipped,
    bool IsDone);
