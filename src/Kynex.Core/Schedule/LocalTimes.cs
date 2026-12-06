using System;
using System.Linq;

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

    /// <summary>
    /// Gets the instant of a local date and time. A time that the clock skips in a daylight saving gap uses the offset
    /// from before the gap, as RFC 5545 says, so it is the same elapsed time after midnight. A time that happens twice is
    /// the earlier instant.
    /// </summary>
    /// <param name="date">The local date.</param>
    /// <param name="time">The local time of day.</param>
    /// <param name="zone">The time zone.</param>
    /// <returns>The instant.</returns>
    public static DateTimeOffset InstantOf(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        DateTime local = date.ToDateTime(time, DateTimeKind.Unspecified);
        TimeSpan offset = zone switch
        {
            _ when zone.IsInvalidTime(local) => zone.GetUtcOffset(local.AddDays(-1)),
            _ when zone.IsAmbiguousTime(local) => zone.GetAmbiguousTimeOffsets(local).Max(),
            _ => zone.GetUtcOffset(local),
        };
        return new DateTimeOffset(local, offset).ToUniversalTime();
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
