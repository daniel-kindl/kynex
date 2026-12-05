using System;
using Android.OS;

namespace Kynex.Android.Platform;

/// <summary>
/// A time provider whose timestamp is the time since boot, with the time that the device sleeps
/// (SystemClock.ElapsedRealtimeNanos, CLOCK_BOOTTIME). <see cref="TimeProvider.System"/> uses CLOCK_MONOTONIC,
/// which stops while the device sleeps, so a rest timer on a locked phone would fall behind (AC-009, AC-012).
/// </summary>
internal sealed class BootTimeProvider : TimeProvider
{
    /// <summary>Gets the number of timestamp ticks in one second: one tick is one nanosecond.</summary>
    public override long TimestampFrequency => 1_000_000_000;

    /// <summary>Gets the time since boot, with the sleep time, in nanoseconds.</summary>
    /// <returns>The timestamp.</returns>
    public override long GetTimestamp()
    {
        return SystemClock.ElapsedRealtimeNanos();
    }
}
