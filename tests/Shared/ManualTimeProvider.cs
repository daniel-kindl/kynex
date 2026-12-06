using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Tests;

/// <summary>
/// A clock that moves only when a test moves it. It has a wall clock and a separate monotonic clock. Advance moves both,
/// as time does. MoveWallClock moves only the wall clock, as a user or the network does when they set the time. A timer
/// of this clock fires in Advance, on the thread of the test, when the monotonic clock reaches its due time.
/// </summary>
/// <param name="start">The first UTC instant of the wall clock.</param>
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private readonly Lock _gate = new();
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _now = start;
    private long _timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>Gets or sets the local time zone. It is UTC unless a test sets it, so a test does not depend on the machine zone.</summary>
    public TimeZoneInfo Zone { get; set; } = TimeZoneInfo.Utc;

    public override TimeZoneInfo LocalTimeZone => Zone;

    /// <summary>Gets the number of timers that have a due time.</summary>
    public int ActiveTimers
    {
        get
        {
            lock (_gate)
            {
                return _timers.Count(static timer => timer.DueAt is not null);
            }
        }
    }

    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }

    public override long GetTimestamp()
    {
        return Interlocked.Read(ref _timestamp);
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ManualTimer timer = new(this, callback, state);
        lock (_gate)
        {
            _timers.Add(timer);
        }

        _ = timer.Change(dueTime, period);
        return timer;
    }

    public void Advance(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        _now += duration;
        long now = Interlocked.Add(ref _timestamp, duration.Ticks);
        foreach (ManualTimer timer in Due(now))
        {
            timer.Fire();
        }
    }

    public void MoveWallClock(TimeSpan change)
    {
        _now += change;
    }

    private ManualTimer[] Due(long now)
    {
        lock (_gate)
        {
            return [.. _timers.Where(timer => timer.DueAt <= now).OrderBy(static timer => timer.DueAt)];
        }
    }

    private void Remove(ManualTimer timer)
    {
        lock (_gate)
        {
            _ = _timers.Remove(timer);
        }
    }

    /// <summary>A timer that fires only when its clock moves.</summary>
    /// <param name="clock">The clock.</param>
    /// <param name="callback">The callback.</param>
    /// <param name="state">The state of the callback.</param>
    private sealed class ManualTimer(ManualTimeProvider clock, TimerCallback callback, object? state) : ITimer
    {
        private long? _dueAt;
        private long _period;

        public long? DueAt
        {
            get
            {
                lock (clock._gate)
                {
                    return _dueAt;
                }
            }
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (clock._gate)
            {
                _dueAt = dueTime == Timeout.InfiniteTimeSpan ? null : clock.GetTimestamp() + dueTime.Ticks;
                _period = period == Timeout.InfiniteTimeSpan ? 0 : period.Ticks;
            }

            return true;
        }

        public void Fire()
        {
            lock (clock._gate)
            {
                if (_dueAt is not { } dueAt)
                {
                    return;
                }

                _dueAt = _period > 0 ? dueAt + _period : null;
            }

            callback(state);
        }

        public void Dispose()
        {
            clock.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            clock.Remove(this);
            return ValueTask.CompletedTask;
        }
    }
}
