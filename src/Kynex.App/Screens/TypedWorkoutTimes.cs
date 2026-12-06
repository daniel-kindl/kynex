using System;
using Kynex.App.Formatting;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The date and times of a workout as the correction shows and reads them: the date in the short date format of the
/// locale, and the times in 24-hour time, in the UTC offset of the start of the workout (invariant 11).
/// </summary>
internal static class TypedWorkoutTimes
{
    /// <summary>Shows the date, the start time and the end time of a workout for the inputs.</summary>
    /// <param name="context">The screen context. Its zone is the fallback for a workout with no stored offset.</param>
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
    /// Reads a typed date and times in the UTC offset of the workout. A workout with no stored offset uses the zone of the
    /// device. An end at or before the start is on the next day.
    /// </summary>
    /// <param name="context">The screen context.</param>
    /// <param name="session">The workout.</param>
    /// <param name="typed">The typed date, start time and end time.</param>
    /// <param name="start">The new start.</param>
    /// <param name="end">The new end.</param>
    /// <returns>True when the typed date and times are valid.</returns>
    public static bool TryRead(ScreenContext context, WorkoutSession session, (string Date, string Start, string End) typed, out DateTimeOffset start, out DateTimeOffset end)
    {
        start = default;
        end = default;
        if (!context.Formatter.TryParseDate(typed.Date, out DateOnly date)
            || !ValueFormatter.TryParseTimeOfDay(typed.Start, out TimeOnly startTime)
            || !ValueFormatter.TryParseTimeOfDay(typed.End, out TimeOnly endTime))
        {
            return false;
        }

        DateTime localStart = date.ToDateTime(startTime);
        DateTime localEnd = endTime > startTime ? date.ToDateTime(endTime) : date.AddDays(1).ToDateTime(endTime);
        TimeSpan offset = session.UtcOffset ?? context.TimeZone.GetUtcOffset(localStart);
        start = new DateTimeOffset(localStart, offset);
        end = new DateTimeOffset(localEnd, offset);
        return true;
    }
}
