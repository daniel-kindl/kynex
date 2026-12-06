using System;
using Kynex.App.Formatting;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The date and times of a workout as the correction shows and reads them: the date in the short date format of the
/// locale, and the times in 24-hour time, in the zone of <see cref="WorkoutCalendar.ZoneOf"/> (invariant 11).
/// </summary>
internal static class TypedWorkoutTimes
{
    private static readonly DateOnly s_firstDate = new(2000, 1, 1);
    private static readonly DateOnly s_lastDate = new(2099, 12, 31);

    /// <summary>Shows the date, the start time and the end time of a workout for the inputs.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="session">The workout.</param>
    /// <returns>The date, the start time and the end time. The end is empty for a workout that did not end.</returns>
    public static (string Date, string Start, string End) Show(ScreenContext context, WorkoutSession session)
    {
        return (
            SessionText.Date(context, session),
            context.Formatter.TimeOfDay(SessionText.LocalStart(context, session)),
            WorkoutCalendar.LocalEnd(session, context.TimeZone) is { } end ? context.Formatter.TimeOfDay(end) : string.Empty);
    }

    /// <summary>
    /// Reads a typed date and times in the zone of the workout. When the device is in the zone of the workout, a new date
    /// takes the UTC offset of the zone on that date, and <see cref="WorkoutCalendar.Resolve"/> gives the rule at a daylight
    /// saving change. An end at or before the start is on the next day. A time that the user did not change keeps its
    /// seconds, and a value that the user did not change keeps its instant. A date before 2000 or after 2099 is not valid.
    /// </summary>
    /// <param name="context">The screen context.</param>
    /// <param name="session">The completed workout.</param>
    /// <param name="typed">The typed date, start time and end time.</param>
    /// <param name="start">The new start.</param>
    /// <param name="end">The new end.</param>
    /// <returns>True when the typed date and times are valid.</returns>
    public static bool TryRead(ScreenContext context, WorkoutSession session, (string Date, string Start, string End) typed, out DateTimeOffset start, out DateTimeOffset end)
    {
        start = default;
        end = default;
        if (session is not { StartedAt: { } oldStart, EndedAt: { } oldEnd }
            || !context.Formatter.TryParseDate(typed.Date, out DateOnly date)
            || date < s_firstDate
            || date > s_lastDate
            || !ValueFormatter.TryParseTimeOfDay(typed.Start, out TimeOnly startTime)
            || !ValueFormatter.TryParseTimeOfDay(typed.End, out TimeOnly endTime))
        {
            return false;
        }

        TimeZoneInfo zone = WorkoutCalendar.ZoneOf(session, context.TimeZone);
        DateTimeOffset shownStart = TimeZoneInfo.ConvertTime(oldStart, zone);
        DateTimeOffset shownEnd = TimeZoneInfo.ConvertTime(oldEnd, zone);
        startTime = KeepSeconds(startTime, shownStart);
        endTime = KeepSeconds(endTime, shownEnd);
        DateTime localStart = date.ToDateTime(startTime);
        DateTime localEnd = (endTime > startTime ? date : date.AddDays(1)).ToDateTime(endTime);
        start = localStart == shownStart.DateTime ? shownStart : WorkoutCalendar.Resolve(localStart, zone);
        end = localEnd == shownEnd.DateTime ? shownEnd : WorkoutCalendar.Resolve(localEnd, zone);
        return true;
    }

    /// <summary>Gives a typed time the seconds of the shown time, when the user did not change the hour and the minute.</summary>
    /// <param name="typed">The typed time, with no seconds.</param>
    /// <param name="shown">The value that the input showed.</param>
    /// <returns>The time to read.</returns>
    private static TimeOnly KeepSeconds(TimeOnly typed, DateTimeOffset shown)
    {
        return typed.Hour == shown.Hour && typed.Minute == shown.Minute ? TimeOnly.FromTimeSpan(shown.TimeOfDay) : typed;
    }
}
