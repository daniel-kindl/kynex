using System;

namespace Kynex.Core.Schedule;

/// <summary>Converts between instants and local dates and times for a time zone.</summary>
internal static class LocalTimes
{
    /// <summary>Gets the local date of an instant.</summary>
    /// <param name="instant">The instant.</param>
    /// <param name="zone">The time zone.</param>
    /// <returns>The date on the wall clock of the zone.</returns>
    public static DateOnly DateOf(DateTimeOffset instant, TimeZoneInfo zone)
    {
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
    }

    /// <summary>Gets the first date from a date on with a weekday. The date itself counts.</summary>
    /// <param name="from">The first date to consider.</param>
    /// <param name="day">The weekday.</param>
    /// <returns>The date.</returns>
    public static DateOnly OnOrAfter(DateOnly from, DayOfWeek day)
    {
        int ahead = ((int)day - (int)from.DayOfWeek + 7) % 7;
        return from.AddDays(ahead);
    }
}
