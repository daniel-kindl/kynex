using System;

namespace Kynex.Tests;

/// <summary>Time zones that a test builds, so that no test depends on the time zone data of the machine.</summary>
internal static class TestZones
{
    /// <summary>
    /// Gets a zone like Central Europe: UTC+1, and UTC+2 from the last Sunday of March at 02:00 to the last Sunday of
    /// October at 03:00. In 2026 the clock skips 02:00 to 03:00 on March 29, and it repeats 02:00 to 03:00 on October 25.
    /// </summary>
    public static TimeZoneInfo CentralEurope { get; } = CreateCentralEurope();

    /// <summary>Gets a zone with a fixed offset from UTC and no daylight saving time.</summary>
    /// <param name="hours">The offset in hours.</param>
    /// <returns>The zone.</returns>
    public static TimeZoneInfo Fixed(int hours)
    {
        string id = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"test{hours:+0;-0}");
        return TimeZoneInfo.CreateCustomTimeZone(id, TimeSpan.FromHours(hours), id, id);
    }

    private static TimeZoneInfo CreateCentralEurope()
    {
        TimeZoneInfo.AdjustmentRule rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            DateTime.MinValue.Date,
            DateTime.MaxValue.Date,
            TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 5, DayOfWeek.Sunday),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 5, DayOfWeek.Sunday));
        return TimeZoneInfo.CreateCustomTimeZone("test-central-europe", TimeSpan.FromHours(1), "test-central-europe", "test CET", "test CEST", [rule]);
    }
}
