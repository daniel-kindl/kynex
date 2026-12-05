using System;
using System.Diagnostics;
using System.Globalization;
using Android.OS;
using Kynex.Android.Platform;
using Kynex.Core.Training;

namespace Kynex.Android.Smoke;

/// <summary>
/// Checks the clock of the composition root (AC-012): the timestamp of <see cref="AppHost.Clock"/> is CLOCK_BOOTTIME,
/// and it is ahead of CLOCK_MONOTONIC by the time that the device slept since boot. The two clocks differ only after
/// the device slept, so the detail "distinguishes=false" tells that this run could not tell them apart.
/// </summary>
internal static class ClockProbe
{
    private const long NANOSECONDS_PER_SECOND = 1_000_000_000;

    private static readonly TimeSpan s_readTolerance = TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan s_sleepTolerance = TimeSpan.FromMilliseconds(50);

    /// <summary>Runs the check and reports the result.</summary>
    public static void Run()
    {
        MonotonicClock clock = AppHost.Clock;
        long before = SystemClock.ElapsedRealtimeNanos();
        long timestamp = clock.GetTimestamp();
        long after = SystemClock.ElapsedRealtimeNanos();
        bool tracksBootTime = clock.TimestampFrequency == NANOSECONDS_PER_SECOND
            && timestamp >= before
            && timestamp <= after
            && TimeSpan.FromTicks((after - before) / 100) <= s_readTolerance;

        TimeSpan boot = clock.GetElapsedTime(0);
        TimeSpan monotonic = Stopwatch.GetElapsedTime(0);
        TimeSpan slept = TimeSpan.FromMilliseconds(SystemClock.ElapsedRealtime() - SystemClock.UptimeMillis());
        TimeSpan difference = (boot - monotonic - slept).Duration();
        bool countsSleep = difference <= s_sleepTolerance;
        bool distinguishes = slept > s_sleepTolerance;

        string detail = string.Create(
            CultureInfo.InvariantCulture,
            $"slept_ms={slept.TotalMilliseconds:F0} boot_minus_monotonic_ms={(boot - monotonic).TotalMilliseconds:F0} error_ms={difference.TotalMilliseconds:F1} distinguishes={distinguishes}");
        if (tracksBootTime && countsSleep)
        {
            SmokeReport.Pass(SmokeChecks.CLOCK_BOOTTIME, detail);
        }
        else
        {
            SmokeReport.Fail(SmokeChecks.CLOCK_BOOTTIME, $"{detail} tracks={tracksBootTime} sleep={countsSleep}");
        }
    }
}
