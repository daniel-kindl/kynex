using System;

namespace Kynex.Core.Progress;

/// <summary>
/// The heart rate of one workout by HR-001: coverage, time-weighted average, peak and zone times. With zero covered time
/// the average, the peak and the zones are unavailable. Kynex never fills a gap with a value.
/// </summary>
/// <param name="Eligible">The active time of the workout: the denominator of the coverage.</param>
/// <param name="Covered">The union of the valid observed intervals.</param>
/// <param name="CoveragePercent">The covered time as a percentage of the eligible time, or 0 with no eligible time.</param>
/// <param name="AverageBpm">The exact time-weighted average, or null with no covered time.</param>
/// <param name="PeakBpm">The largest valid sample in a covered interval, or null with no covered time.</param>
/// <param name="Zones">The time in each zone.</param>
public sealed record HeartRateSummary(TimeSpan Eligible, TimeSpan Covered, decimal CoveragePercent, decimal? AverageBpm, int? PeakBpm, ZoneTimes Zones)
{
    /// <summary>Gets a value indicating whether the workout has covered time. Without it, the UI shows Unavailable.</summary>
    public bool IsAvailable => Covered > TimeSpan.Zero;

    /// <summary>Gets the average rounded half away from zero to whole bpm, for display, or null with no covered time.</summary>
    public int? RoundedAverageBpm => AverageBpm is { } average ? (int)Math.Round(average, MidpointRounding.AwayFromZero) : null;
}
