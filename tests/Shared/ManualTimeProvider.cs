using System;

namespace Kynex.Tests;

/// <summary>
/// A clock that moves only when a test moves it. It has a wall clock and a separate monotonic clock. Advance moves both,
/// as time does. MoveWallClock moves only the wall clock, as a user or the network does when they set the time.
/// </summary>
/// <param name="start">The first UTC instant of the wall clock.</param>
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    private long _timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>Gets or sets the local time zone. It is UTC unless a test sets it, so a test does not depend on the machine zone.</summary>
    public TimeZoneInfo Zone { get; set; } = TimeZoneInfo.Utc;

    public override TimeZoneInfo LocalTimeZone => Zone;

    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }

    public override long GetTimestamp()
    {
        return _timestamp;
    }

    public void Advance(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        _now += duration;
        _timestamp += duration.Ticks;
    }

    public void MoveWallClock(TimeSpan change)
    {
        _now += change;
    }
}
