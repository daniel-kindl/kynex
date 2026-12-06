using System;

namespace Kynex.Tests;

/// <summary>
/// Time zones for the tests. Each zone is built in code, so a test does not depend on the time zone data of the machine.
/// </summary>
internal static class TestZones
{
    /// <summary>
    /// Gets a zone with the rules of Europe/Bratislava: UTC+01:00 in winter and UTC+02:00 in summer. The clock moves
    /// from 02:00 to 03:00 on the last Sunday of March, and from 03:00 back to 02:00 on the last Sunday of October. In
    /// 2026 these days are 29 March and 25 October.
    /// </summary>
    public static TimeZoneInfo Bratislava { get; } = TimeZoneInfo.CreateCustomTimeZone(
        "Test/Bratislava",
        TimeSpan.FromHours(1),
        "Bratislava",
        "CET",
        "CEST",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                DateTime.MinValue.Date,
                DateTime.MaxValue.Date,
                TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0, DateTimeKind.Unspecified), 3, 5, DayOfWeek.Sunday),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0, DateTimeKind.Unspecified), 10, 5, DayOfWeek.Sunday)),
        ]);

    /// <summary>Gets a zone with the fixed offset UTC-05:00 and no daylight saving time.</summary>
    public static TimeZoneInfo FixedMinusFive { get; } = TimeZoneInfo.CreateCustomTimeZone("Test/MinusFive", TimeSpan.FromHours(-5), "Minus five", "Minus five");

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
