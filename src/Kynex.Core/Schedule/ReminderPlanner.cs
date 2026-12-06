using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.Schedule;

/// <summary>
/// Decides which reminders are due and which one is next (R-023). It is a pure function of the state, the instant and
/// the time zone, so a test gives the clock and the zone. A reminder exists only when the user turned the reminders on
/// and gave the assignment a time (P-006).
/// </summary>
public static class ReminderPlanner
{
    /// <summary>The first date before today that can still have a due reminder: a reminder just before midnight.</summary>
    private const int DAYS_BEFORE = 1;

    /// <summary>The last date after today to look at. A weekly assignment has an occurrence within 8 days.</summary>
    private const int DAYS_AFTER = 8;

    /// <summary>Gets how late a reminder can show: 30 minutes after its time. A later one is dropped.</summary>
    public static TimeSpan LateTolerance { get; } = TimeSpan.FromMinutes(30);

    /// <summary>Plans the reminders for an instant.</summary>
    /// <param name="input">The state of the schedule and of the workouts.</param>
    /// <param name="now">The instant now, on the wall clock.</param>
    /// <param name="zone">The local time zone now.</param>
    /// <param name="catchUp">
    /// True when a reminder whose time just passed can still show: after an alarm, a restart or a clock change. False
    /// after an edit or a launch, so that turning the reminders on at 18:05 does not alert for 18:00.
    /// </param>
    /// <returns>The plan.</returns>
    public static ReminderPlan Plan(ReminderInput input, DateTimeOffset now, TimeZoneInfo zone, bool catchUp)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(zone);
        if (!input.Schedule.RemindersEnabled)
        {
            return new ReminderPlan([], Next: null);
        }

        HashSet<OccurrenceKey> decided = [.. input.Decided];
        HashSet<DateOnly> trained = [.. input.CompletedStarts.Select(start => LocalTimes.DateOf(start, zone))];
        ReminderOccurrence[] candidates = [.. Candidates(input, LocalTimes.DateOf(now, zone), zone)
            .Where(occurrence => !input.Schedule.IsSkipped(occurrence.AssignmentId, occurrence.Date) && !decided.Contains(occurrence.Key))
            .OrderBy(static occurrence => occurrence.Due)
            .ThenBy(static occurrence => occurrence.AssignmentId)];
        DueReminder[] due = catchUp
            ? [.. candidates
                .Where(occurrence => occurrence.Due <= now && occurrence.Due > now - LateTolerance)
                .Select(occurrence => new DueReminder(occurrence, Suppress(input, trained, occurrence)))]
            : [];
        ReminderOccurrence? next = candidates.FirstOrDefault(occurrence => occurrence.Due > now && !trained.Contains(occurrence.Date));
        return new ReminderPlan(due, next);
    }

    private static ReminderSuppression Suppress(ReminderInput input, HashSet<DateOnly> trained, ReminderOccurrence occurrence)
    {
        return (input.WorkoutOpen, trained.Contains(occurrence.Date)) switch
        {
            (true, _) => ReminderSuppression.WorkoutOpen,
            (false, true) => ReminderSuppression.Completed,
            _ => ReminderSuppression.None,
        };
    }

    private static IEnumerable<ReminderOccurrence> Candidates(ReminderInput input, DateOnly today, TimeZoneInfo zone)
    {
        foreach (ScheduleAssignment assignment in input.Schedule.Assignments)
        {
            if (assignment.ReminderTime is not { } time || !input.RoutineNames.TryGetValue(assignment.RoutineId, out string? name))
            {
                continue;
            }

            for (int offset = -DAYS_BEFORE; offset <= DAYS_AFTER; offset++)
            {
                DateOnly date = today.AddDays(offset);
                if (date.DayOfWeek == assignment.Day)
                {
                    yield return new ReminderOccurrence(assignment.Id, assignment.RoutineId, name, date, LocalTimes.InstantOf(date, time, zone));
                }
            }
        }
    }
}
