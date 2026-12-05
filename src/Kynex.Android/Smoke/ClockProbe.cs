using System;
using System.Diagnostics;
using System.Globalization;
using Android.OS;
using Kynex.Android.Platform;

namespace Kynex.Android.Smoke;

/// <summary>
/// Checks the clock of the composition root (AC-012): its inner timestamp is CLOCK_BOOTTIME, and it is ahead of
/// CLOCK_MONOTONIC by the time that the device slept since boot.
/// </summary>
internal static class ClockProbe
{
    private static readonly TimeSpan s_readTolerance = TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan s_sleepTolerance = TimeSpan.FromMilliseconds(50);

    /// <summary>Runs the check and reports the result.</summary>
    public static void Run()
    {
        BootTimeProvider provider = new();
        long before = SystemClock.ElapsedRealtimeNanos();
        long timestamp = provider.GetTimestamp();
        long after = SystemClock.ElapsedRealtimeNanos();
        bool tracksBootTime = timestamp >= before && timestamp <= after && TimeSpan.FromTicks((after - before) / 100) <= s_readTolerance;

        TimeSpan boot = provider.GetElapsedTime(0);
        TimeSpan monotonic = Stopwatch.GetElapsedTime(0);
        TimeSpan slept = TimeSpan.FromMilliseconds(SystemClock.ElapsedRealtime() - SystemClock.UptimeMillis());
        TimeSpan difference = (boot - monotonic - slept).Duration();
        bool countsSleep = difference <= s_sleepTolerance;
        bool processClock = AppHost.Clock.TimestampFrequency == provider.TimestampFrequency;

        string detail = string.Create(
            CultureInfo.InvariantCulture,
            $"slept_ms={slept.TotalMilliseconds:F0} boot_minus_monotonic_ms={(boot - monotonic).TotalMilliseconds:F0} error_ms={difference.TotalMilliseconds:F1}");
        if (tracksBootTime && countsSleep && processClock)
        {
            SmokeReport.Pass(SmokeChecks.CLOCK_BOOTTIME, detail);
        }
        else
        {
            SmokeReport.Fail(SmokeChecks.CLOCK_BOOTTIME, $"{detail} tracks={tracksBootTime} sleep={countsSleep} process={processClock}");
        }
    }
}
