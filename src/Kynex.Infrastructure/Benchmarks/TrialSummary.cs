using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Infrastructure.Benchmarks;

/// <summary>
/// The statistics of one PERF-001 operation (AC-039). A failed or timed-out trial is a failure. It stays in the count
/// and ranks after each time, so it is never discarded. The percentiles use the nearest rank.
/// </summary>
public sealed class TrialSummary
{
    private TrialSummary(int count, int failures, TimeSpan? median, TimeSpan? p95)
    {
        Count = count;
        Failures = failures;
        Median = median;
        P95 = p95;
    }

    /// <summary>Gets the number of trials, with the failures.</summary>
    public int Count { get; }

    /// <summary>Gets the number of failed or timed-out trials.</summary>
    public int Failures { get; }

    /// <summary>Gets the median, or null when it falls on a failure or no trial ran.</summary>
    public TimeSpan? Median { get; }

    /// <summary>Gets the 95th percentile, or null when it falls on a failure or no trial ran.</summary>
    public TimeSpan? P95 { get; }

    /// <summary>Summarizes the trials of one operation.</summary>
    /// <param name="trials">The time of each trial, or null for a failed or timed-out trial.</param>
    /// <returns>The summary.</returns>
    public static TrialSummary From(IReadOnlyCollection<TimeSpan?> trials)
    {
        ArgumentNullException.ThrowIfNull(trials);
        TimeSpan[] times = [.. trials.OfType<TimeSpan>().Order()];
        int count = trials.Count;
        return new TrialSummary(count, count - times.Length, Rank(times, count, 0.50), Rank(times, count, 0.95));
    }

    /// <summary>Tells whether the 95th percentile is at or under a limit. No trials, or a p95 on a failure, never meet it.</summary>
    /// <param name="limit">The limit of the operation.</param>
    /// <returns>True when the p95 is at or under the limit.</returns>
    public bool Meets(TimeSpan limit)
    {
        return P95 is { } p95 && p95 <= limit;
    }

    private static TimeSpan? Rank(TimeSpan[] times, int count, double percentile)
    {
        if (count == 0)
        {
            return null;
        }

        int rank = (int)Math.Ceiling(percentile * count);
        return rank <= times.Length ? times[rank - 1] : null;
    }
}
