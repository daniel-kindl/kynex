using System;

namespace Kynex.Core.HealthSync;

/// <summary>The wait before the next attempt after a transient Health Connect failure.</summary>
public static class HealthRetry
{
    private static readonly TimeSpan s_first = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan s_longest = TimeSpan.FromHours(1);

    /// <summary>Gets the wait after a number of failed attempts: 30 seconds, then two times longer for each attempt, up to 1 hour.</summary>
    /// <param name="attempts">The failed attempts, from 1.</param>
    /// <returns>The wait.</returns>
    public static TimeSpan Delay(int attempts)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempts, 1);
        TimeSpan delay = s_first;
        for (int attempt = 1; attempt < attempts && delay < s_longest; attempt++)
        {
            delay *= 2;
        }

        return delay < s_longest ? delay : s_longest;
    }
}
