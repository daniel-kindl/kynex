using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kynex.Core.Schedule;

/// <summary>
/// The weekly schedule (UC-08, R-022, R-023): routine assignments on weekdays, the occurrences that the user skipped,
/// and the reminder switch. The schedule keeps only routine identifiers and dates. A change to it never changes a
/// routine or a workout session. The reminder switch is off until the user turns it on (P-006).
/// </summary>
public sealed class WeeklySchedule
{
    private readonly List<ScheduleAssignment> _assignments;
    private readonly HashSet<SkippedOccurrence> _skips;

    private WeeklySchedule(bool remindersEnabled, IEnumerable<ScheduleAssignment> assignments, IEnumerable<SkippedOccurrence> skips)
    {
        RemindersEnabled = remindersEnabled;
        _assignments = [.. assignments];
        _skips = [.. skips];
    }

    /// <summary>Gets a value indicating whether the user turned the reminders on.</summary>
    public bool RemindersEnabled { get; private set; }

    /// <summary>Gets the assignments, in the order of their creation.</summary>
    public IReadOnlyList<ScheduleAssignment> Assignments => _assignments;

    /// <summary>Gets the skipped occurrences, the earliest date first.</summary>
    public IReadOnlyList<SkippedOccurrence> Skips => [.. _skips.OrderBy(static skip => skip.Date).ThenBy(static skip => skip.AssignmentId)];

    /// <summary>Creates an empty schedule with the reminders off.</summary>
    /// <returns>The schedule.</returns>
    public static WeeklySchedule Create()
    {
        return new WeeklySchedule(remindersEnabled: false, [], []);
    }

    /// <summary>Restores a stored schedule.</summary>
    /// <param name="remindersEnabled">The stored reminder switch.</param>
    /// <param name="assignments">The stored assignments, in order.</param>
    /// <param name="skips">The stored skipped occurrences.</param>
    /// <returns>The schedule.</returns>
    /// <exception cref="InvalidDataException">
    /// An identifier is in the schedule more than once, a routine is planned twice on a weekday, a time is not a whole
    /// minute, or a skip has no assignment or the wrong weekday.
    /// </exception>
    public static WeeklySchedule Restore(bool remindersEnabled, IEnumerable<ScheduleAssignment> assignments, IEnumerable<SkippedOccurrence> skips)
    {
        ArgumentNullException.ThrowIfNull(assignments);
        ArgumentNullException.ThrowIfNull(skips);
        WeeklySchedule schedule = new(remindersEnabled, assignments, skips);
        HashSet<Guid> ids = [];
        HashSet<(Guid, DayOfWeek)> planned = [];
        bool consistent = schedule._assignments.TrueForAll(assignment =>
            Enum.IsDefined(assignment.Day)
            && IsWholeMinute(assignment.ReminderTime)
            && ids.Add(assignment.Id)
            && planned.Add((assignment.RoutineId, assignment.Day)));
        consistent = consistent && schedule._skips.All(skip => schedule.Find(skip.AssignmentId) is { } assignment && assignment.Day == skip.Date.DayOfWeek);
        return consistent ? schedule : throw new InvalidDataException("The stored schedule is not consistent.");
    }

    /// <summary>Tells whether an occurrence is skipped.</summary>
    /// <param name="assignmentId">The assignment.</param>
    /// <param name="date">The local date of the occurrence.</param>
    /// <returns>True when the user skipped the occurrence.</returns>
    public bool IsSkipped(Guid assignmentId, DateOnly date)
    {
        return _skips.Contains(new SkippedOccurrence(assignmentId, date));
    }

    /// <summary>Plans a routine on a weekday. The assignment has no reminder time.</summary>
    /// <param name="id">The stable identifier of the assignment.</param>
    /// <param name="routineId">The routine.</param>
    /// <param name="day">The weekday.</param>
    /// <returns>The result of the change.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The weekday is not a defined value.</exception>
    public ScheduleChange Assign(Guid id, Guid routineId, DayOfWeek day)
    {
        RequireDay(day);
        if (Find(id) is not null)
        {
            return ScheduleChange.DuplicateIdentifier;
        }

        if (IsPlanned(routineId, day))
        {
            return ScheduleChange.DuplicateAssignment;
        }

        _assignments.Add(new ScheduleAssignment(id, routineId, day, ReminderTime: null));
        return ScheduleChange.Applied;
    }

    /// <summary>
    /// Moves an assignment to another weekday. The routine and the time stay. The skips of the assignment go, because
    /// their dates no longer have its weekday.
    /// </summary>
    /// <param name="id">The assignment.</param>
    /// <param name="day">The new weekday.</param>
    /// <returns>The result of the change.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The weekday is not a defined value.</exception>
    public ScheduleChange Move(Guid id, DayOfWeek day)
    {
        RequireDay(day);
        if (Find(id) is not { } assignment)
        {
            return ScheduleChange.UnknownAssignment;
        }

        if (assignment.Day == day)
        {
            return ScheduleChange.Applied;
        }

        if (IsPlanned(assignment.RoutineId, day))
        {
            return ScheduleChange.DuplicateAssignment;
        }

        Replace(assignment with { Day = day });
        _ = _skips.RemoveWhere(skip => skip.AssignmentId == id);
        return ScheduleChange.Applied;
    }

    /// <summary>Removes an assignment and its skips.</summary>
    /// <param name="id">The assignment.</param>
    /// <returns>The result of the change.</returns>
    public ScheduleChange Remove(Guid id)
    {
        int index = _assignments.FindIndex(assignment => assignment.Id == id);
        if (index < 0)
        {
            return ScheduleChange.UnknownAssignment;
        }

        _assignments.RemoveAt(index);
        _ = _skips.RemoveWhere(skip => skip.AssignmentId == id);
        return ScheduleChange.Applied;
    }

    /// <summary>Sets or clears the local time of the reminder of an assignment.</summary>
    /// <param name="id">The assignment.</param>
    /// <param name="time">The time of day in whole minutes, or null for no reminder.</param>
    /// <returns>The result of the change.</returns>
    public ScheduleChange SetReminderTime(Guid id, TimeOnly? time)
    {
        if (Find(id) is not { } assignment)
        {
            return ScheduleChange.UnknownAssignment;
        }

        if (!IsWholeMinute(time))
        {
            return ScheduleChange.InvalidTime;
        }

        Replace(assignment with { ReminderTime = time });
        return ScheduleChange.Applied;
    }

    /// <summary>Skips the occurrence of an assignment on a date. The assignment, its routine and the workouts stay.</summary>
    /// <param name="id">The assignment.</param>
    /// <param name="date">The local date of the occurrence.</param>
    /// <returns>The result of the change.</returns>
    public ScheduleChange Skip(Guid id, DateOnly date)
    {
        if (Find(id) is not { } assignment)
        {
            return ScheduleChange.UnknownAssignment;
        }

        if (assignment.Day != date.DayOfWeek)
        {
            return ScheduleChange.WrongWeekday;
        }

        _ = _skips.Add(new SkippedOccurrence(id, date));
        return ScheduleChange.Applied;
    }

    /// <summary>Takes back the skip of an occurrence.</summary>
    /// <param name="id">The assignment.</param>
    /// <param name="date">The local date of the occurrence.</param>
    /// <returns>The result of the change.</returns>
    public ScheduleChange Unskip(Guid id, DateOnly date)
    {
        if (Find(id) is null)
        {
            return ScheduleChange.UnknownAssignment;
        }

        _ = _skips.Remove(new SkippedOccurrence(id, date));
        return ScheduleChange.Applied;
    }

    /// <summary>Turns the reminders on or off. The assignments and their times stay.</summary>
    /// <param name="enabled">True to turn the reminders on.</param>
    public void SetRemindersEnabled(bool enabled)
    {
        RemindersEnabled = enabled;
    }

    /// <summary>Checks that a weekday is a defined value.</summary>
    /// <param name="day">The weekday.</param>
    /// <exception cref="ArgumentOutOfRangeException">The weekday is not a defined value.</exception>
    internal static void RequireDay(DayOfWeek day)
    {
        if (!Enum.IsDefined(day))
        {
            throw new ArgumentOutOfRangeException(nameof(day), day, "The weekday is not a defined value.");
        }
    }

    private static bool IsWholeMinute(TimeOnly? time)
    {
        return time is null || time.Value.Ticks % TimeSpan.TicksPerMinute == 0;
    }

    private ScheduleAssignment? Find(Guid id)
    {
        return _assignments.Find(assignment => assignment.Id == id);
    }

    private bool IsPlanned(Guid routineId, DayOfWeek day)
    {
        return _assignments.Exists(assignment => assignment.RoutineId == routineId && assignment.Day == day);
    }

    private void Replace(ScheduleAssignment changed)
    {
        _assignments[_assignments.FindIndex(assignment => assignment.Id == changed.Id)] = changed;
    }
}
