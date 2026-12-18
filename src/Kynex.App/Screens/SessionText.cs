using System;
using System.Linq;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>Shared text about a session: its start, its times and its size.</summary>
internal static class SessionText
{
    /// <summary>Gets the start of a workout in the local time of its start (invariant 11).</summary>
    /// <param name="context">The screen context. Its zone is the fallback for a workout with no stored offset.</param>
    /// <param name="session">The workout.</param>
    /// <returns>The local start, or the smallest value for a draft.</returns>
    public static DateTimeOffset LocalStart(ScreenContext context, WorkoutSession session)
    {
        return WorkoutCalendar.LocalStart(session, context.TimeZone) ?? DateTimeOffset.MinValue;
    }

    /// <summary>Gets the date of a workout: the local date of its start.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="session">The workout.</param>
    /// <returns>For example "12/5/2026".</returns>
    public static string Date(ScreenContext context, WorkoutSession session)
    {
        return context.Formatter.Date(DateOnly.FromDateTime(LocalStart(context, session).DateTime));
    }

    /// <summary>Gets the short date of a workout for a chart: day and month, with the year only in an earlier year.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="session">The workout.</param>
    /// <returns>For example "5 Dec".</returns>
    public static string ShortDate(ScreenContext context, WorkoutSession session)
    {
        return context.Formatter.ShortDate(DateOnly.FromDateTime(LocalStart(context, session).DateTime), Today(context));
    }

    /// <summary>Gets the local date of today.</summary>
    /// <param name="context">The screen context.</param>
    /// <returns>The date of today in the local time zone.</returns>
    public static DateOnly Today(ScreenContext context)
    {
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(context.Services.Clock.GetUtcNow(), context.TimeZone).DateTime);
    }

    /// <summary>Gets the end time of a workout in the local time of its start, with "next day" when it ends on a later date.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="session">The workout.</param>
    /// <returns>For example "00:40 (next day)", or the absent text for a workout that did not end.</returns>
    public static string EndTime(ScreenContext context, WorkoutSession session)
    {
        if (WorkoutCalendar.LocalEnd(session, context.TimeZone) is not { } end)
        {
            return context.Formatter.Format(TextKey.VALUE_ABSENT);
        }

        string time = context.Formatter.TimeOfDay(end);
        return end.Date > LocalStart(context, session).Date ? context.Formatter.Format(TextKey.TIME_NEXT_DAY, time) : time;
    }

    /// <summary>Gets the date of a finished workout: the local date of its start.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="workout">The workout.</param>
    /// <param name="zone">The zone of the device when the list read the workouts.</param>
    /// <returns>For example "12/5/2026".</returns>
    public static string Date(ScreenContext context, WorkoutSummary workout, TimeZoneInfo zone)
    {
        return context.Formatter.Date(DateOnly.FromDateTime(WorkoutCalendar.LocalStart(workout, zone).DateTime));
    }

    /// <summary>Gets the start and the end time of a finished workout, with "next day" when it ends on a later date.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="workout">The workout.</param>
    /// <param name="zone">The zone of the device when the list read the workouts.</param>
    /// <returns>For example "23:30 to 00:40 (next day)".</returns>
    public static string Times(ScreenContext context, WorkoutSummary workout, TimeZoneInfo zone)
    {
        DateTimeOffset start = WorkoutCalendar.LocalStart(workout, zone);
        DateTimeOffset end = WorkoutCalendar.LocalEnd(workout, zone);
        string range = context.Formatter.Format(TextKey.TIME_RANGE, context.Formatter.TimeOfDay(start), context.Formatter.TimeOfDay(end));
        return end.Date > start.Date ? context.Formatter.Format(TextKey.TIME_NEXT_DAY, range) : range;
    }

    /// <summary>Gets the first start of a session.</summary>
    /// <param name="session">The session.</param>
    /// <returns>The UTC instant, or null for a draft.</returns>
    public static DateTimeOffset? StartedAt(WorkoutSession session)
    {
        return session.ActivePeriods.Count > 0 ? session.ActivePeriods[0].Start : null;
    }

    /// <summary>Gets the number of exercises and sets of a session, as text.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="session">The session.</param>
    /// <returns>For example "Exercises: 2 · Sets: 6".</returns>
    public static string Size(ScreenContext context, WorkoutSession session)
    {
        return Size(context, session.Activities.Count, session.Activities.Sum(static activity => activity.Sets.Count));
    }

    /// <summary>Gets the number of exercises and sets of a finished workout, as text.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="workout">The workout.</param>
    /// <returns>For example "Exercises: 2 · Sets: 6".</returns>
    public static string Size(ScreenContext context, WorkoutSummary workout)
    {
        return Size(context, workout.ActivityCount, workout.SetCount);
    }

    private static string Size(ScreenContext context, int activities, int sets)
    {
        return context.Formatter.Format(TextKey.SESSION_SIZE, context.Formatter.Count(activities), context.Formatter.Count(sets));
    }

    /// <summary>Gets the position of a set as text. A warm-up set says so.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="set">The set.</param>
    /// <param name="number">The position, from 1.</param>
    /// <returns>For example "Set 2", or "Set 1, warm-up".</returns>
    public static string SetNumber(ScreenContext context, WorkingSet set, int number)
    {
        return context.Formatter.Format(set.IsWarmup ? TextKey.SET_NUMBER_WARM_UP : TextKey.SET_NUMBER, context.Formatter.Count(number));
    }
}
