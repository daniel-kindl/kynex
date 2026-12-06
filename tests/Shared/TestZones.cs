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
}
