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

    /// <summary>
    /// Gets how late a reminder can show: 70 minutes after its time. Android can delay an inexact alarm by up to 60
    /// minutes, so a shorter tolerance would drop the reminder of a user who did not allow exact alarms. A later one is
    /// dropped and the log records it. One tolerance serves each trigger, so that the order of two checks does not
    /// change what the user sees.
    /// </summary>
    public static TimeSpan LateTolerance { get; } = TimeSpan.FromMinutes(70);

    /// <summary>Plans the reminders for an instant.</summary>
    /// <param name="input">The state of the schedule and of the workouts.</param>
    /// <param name="now">The instant now, on the wall clock.</param>
    /// <param name="zone">The local time zone now.</param>
    /// <param name="catchUp">
    /// True when a reminder whose time passed less than <see cref="LateTolerance"/> ago is due now: after an alarm, a
    /// restart or a clock change. False after an edit or a launch. Such a reminder is then not due, but it stays the next
    /// one, so that a new alarm for it fires at once and the alarm check shows it.
    /// </param>
    /// <returns>The plan.</returns>
    public static ReminderPlan Plan(ReminderInput input, DateTimeOffset now, TimeZoneInfo zone, bool catchUp)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(zone);
        if (!input.Schedule.RemindersEnabled)
        {
            return new ReminderPlan([], [], Next: null);
        }

        HashSet<DateOnly> trained = [.. input.CompletedStarts.Select(start => LocalTimes.DateOf(start, zone))];
        ReminderOccurrence[] candidates = [.. Undecided(input, now, zone)];
        DateTimeOffset earliest = now - LateTolerance;
        DueReminder[] due = catchUp
            ? [.. candidates
                .Where(occurrence => occurrence.Due <= now && occurrence.Due > earliest)
                .Select(occurrence => new DueReminder(occurrence, Suppress(input, trained, occurrence)))]
            : [];
        DueReminder[] expired = [.. candidates
            .Where(occurrence => occurrence.Due <= earliest)
            .Select(occurrence => new DueReminder(occurrence, trained.Contains(occurrence.Date) ? ReminderSuppression.Completed : ReminderSuppression.TooLate))];
        DateTimeOffset firstPending = catchUp ? now : earliest;
        ReminderOccurrence? next = candidates.FirstOrDefault(occurrence => occurrence.Due > firstPending && !trained.Contains(occurrence.Date));
        return new ReminderPlan(due, expired, next);
    }

    /// <summary>
    /// Finds the reminders whose time is before an instant and that have no decision. An edit that arms a reminder
    /// stores a decision for each of them, so that the edit never alerts for a time that passed.
    /// </summary>
    /// <param name="input">The state of the schedule and of the workouts.</param>
    /// <param name="now">The instant now, on the wall clock.</param>
    /// <param name="zone">The local time zone now.</param>
    /// <param name="assignmentId">The only assignment to look at, or null to look at each assignment.</param>
    /// <returns>The occurrences, the earliest first. The list is empty when the reminders are off.</returns>
    public static IReadOnlyList<ReminderOccurrence> Passed(ReminderInput input, DateTimeOffset now, TimeZoneInfo zone, Guid? assignmentId = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(zone);
        return input.Schedule.RemindersEnabled
            ? [.. Undecided(input, now, zone).Where(occurrence => occurrence.Due < now && (assignmentId is null || occurrence.AssignmentId == assignmentId))]
            : [];
    }

    private static IEnumerable<ReminderOccurrence> Undecided(ReminderInput input, DateTimeOffset now, TimeZoneInfo zone)
    {
        HashSet<OccurrenceKey> decided = [.. input.Decided];
        return Candidates(input, LocalTimes.DateOf(now, zone), zone)
            .Where(occurrence => !input.Schedule.IsSkipped(occurrence.AssignmentId, occurrence.Date) && !decided.Contains(occurrence.Key))
            .OrderBy(static occurrence => occurrence.Due)
            .ThenBy(static occurrence => occurrence.AssignmentId);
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
