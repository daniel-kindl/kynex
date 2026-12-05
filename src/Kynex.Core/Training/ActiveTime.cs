using System;
using System.Collections.Generic;

namespace Kynex.Core.Training;

/// <summary>Interval math on the active periods of a session. Paused time is not active time.</summary>
internal static class ActiveTime
{
    /// <summary>Gets the part of the time from start to end in which the session was active.</summary>
    /// <param name="activePeriods">The active periods of the session.</param>
    /// <param name="start">The start of the time.</param>
    /// <param name="end">The end of the time.</param>
    /// <param name="at">The instant now: the end of an active period that is still open.</param>
    /// <returns>The active time, never negative.</returns>
    public static TimeSpan Between(IEnumerable<ActivePeriod> activePeriods, DateTimeOffset start, DateTimeOffset end, DateTimeOffset at)
    {
        TimeSpan total = TimeSpan.Zero;
        foreach (ActivePeriod active in activePeriods)
        {
            DateTimeOffset overlapStart = active.Start > start ? active.Start : start;
            DateTimeOffset activeEnd = active.End ?? at;
            DateTimeOffset overlapEnd = activeEnd < end ? activeEnd : end;
            total += Positive(overlapEnd - overlapStart);
        }

        return total;
    }

    /// <summary>Gives the value, or zero when the value is negative.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The value, never negative.</returns>
    public static TimeSpan Positive(TimeSpan value)
    {
        return value > TimeSpan.Zero ? value : TimeSpan.Zero;
    }
}
