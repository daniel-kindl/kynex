using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.Schedule;

/// <summary>
/// What the screens show of the schedule: the reminder switch, the local date today and each assignment with the state
/// of its next occurrence. The assignments are in weekday order, then in reminder time order with no time last, then by
/// routine name.
/// </summary>
/// <param name="RemindersEnabled">True when the user turned the reminders on.</param>
/// <param name="Today">The local date of the clock now.</param>
/// <param name="Planned">The assignments.</param>
public sealed record ScheduleOverview(bool RemindersEnabled, DateOnly Today, IReadOnlyList<PlannedRoutine> Planned)
{
    /// <summary>Builds the overview from the stored schedule.</summary>
    /// <param name="schedule">The schedule.</param>
    /// <param name="routineNames">The current name of each routine. An assignment whose routine has no name is left out.</param>
    /// <param name="completedStarts">When the completed workouts started, from two days before now.</param>
    /// <param name="now">The instant now.</param>
    /// <param name="zone">The local time zone.</param>
    /// <returns>The overview.</returns>
    internal static ScheduleOverview Build(
        WeeklySchedule schedule,
        IReadOnlyDictionary<Guid, string> routineNames,
        IReadOnlyList<DateTimeOffset> completedStarts,
        DateTimeOffset now,
        TimeZoneInfo zone)
    {
        DateOnly today = LocalTimes.DateOf(now, zone);
        HashSet<DateOnly> trained = [.. completedStarts.Select(start => LocalTimes.DateOf(start, zone))];
        IEnumerable<PlannedRoutine> planned = schedule.Assignments
            .Where(assignment => routineNames.ContainsKey(assignment.RoutineId))
            .Select(assignment =>
            {
                DateOnly next = LocalTimes.OnOrAfter(today, assignment.Day);
                return new PlannedRoutine(
                    assignment.Id,
                    assignment.RoutineId,
                    routineNames[assignment.RoutineId],
                    assignment.Day,
                    assignment.ReminderTime,
                    next,
                    schedule.IsSkipped(assignment.Id, next),
                    trained.Contains(next));
            })
            .OrderBy(static item => item.Day)
            .ThenBy(static item => item.ReminderTime ?? TimeOnly.MaxValue)
            .ThenBy(static item => item.RoutineName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static item => item.AssignmentId);
        return new ScheduleOverview(schedule.RemindersEnabled, today, [.. planned]);
    }
}
