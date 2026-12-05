using System;
using System.Threading;

namespace Kynex.Core.Training;

/// <summary>
/// The clock of one process (Invariant 11). It reads the wall clock once, when it is created. After that it moves
/// only with the monotonic timestamp of the inner clock, so a change of the wall clock while the process runs does not
/// move a rest timer or a cardio time. Kynex stores the UTC instants that it gives, never its anchor. A new process
/// creates a new clock and reads the wall clock again.
/// </summary>
/// <remarks>
/// The timestamp of the inner clock must also count the time in which the device sleeps. Otherwise a rest that runs
/// while the screen is locked shows too much remaining time. On Linux and Android, <see cref="TimeProvider.System"/>
/// reads a monotonic clock that stops in deep sleep. So the Android host must give an inner clock that reads
/// the Android elapsed realtime clock (CLOCK_BOOTTIME). Issue #11 adds it.
/// </remarks>
public sealed class MonotonicClock : TimeProvider
{
    private readonly TimeProvider _inner;
    private readonly DateTimeOffset _anchor;
    private readonly long _anchorTimestamp;

    /// <summary>Creates the clock and anchors it to the wall clock now.</summary>
    /// <param name="inner">The clock that gives the wall clock and the monotonic timestamp.</param>
    public MonotonicClock(TimeProvider inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        _inner = inner;
        _anchorTimestamp = inner.GetTimestamp();
        _anchor = inner.GetUtcNow();
    }

    /// <inheritdoc/>
    public override long TimestampFrequency => _inner.TimestampFrequency;

    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => _inner.LocalTimeZone;

    /// <summary>Gets the anchor plus the monotonic time since the anchor.</summary>
    /// <returns>The UTC instant now.</returns>
    public override DateTimeOffset GetUtcNow()
    {
        return _anchor + _inner.GetElapsedTime(_anchorTimestamp);
    }

    /// <inheritdoc/>
    public override long GetTimestamp()
    {
        return _inner.GetTimestamp();
    }

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        return _inner.CreateTimer(callback, state, dueTime, period);
    }
}
