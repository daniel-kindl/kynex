using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>
/// Interprets the heart rate ledger of a workout by HR-001. A valid sample at time t covers the interval from t up to the
/// first of the next ledger entry, t + 5 s and the end of its active period. Each sensor event ends the sample before it,
/// so a disconnect, a permission loss, an outage or a sensor change is never bridged. A sample in a pause covers nothing and
/// does not reach into the next active period. The calculation works in exact ticks and never changes the ledger.
/// </summary>
public static class HeartRateMetrics
{
    private const int LOWEST_VALID_BPM = 20;
    private const int HIGHEST_VALID_BPM = 300;

    private static readonly TimeSpan s_longestSample = TimeSpan.FromSeconds(5);

    /// <summary>Calculates the heart rate of a workout.</summary>
    /// <param name="session">The workout. Its active periods give the eligible time.</param>
    /// <param name="ledger">The heart rate ledger of the workout, in the order of receipt.</param>
    /// <param name="zones">The zone snapshot to apply.</param>
    /// <param name="now">The end of an active period that has not ended.</param>
    /// <returns>The summary.</returns>
    public static HeartRateSummary Calculate(WorkoutSession session, IReadOnlyList<HeartRateEntry> ledger, ZoneSnapshot zones, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(zones);
        ActiveSpan[] periods = Spans(session, now);
        Accumulator total = new(zones);
        foreach (HeartRatePoint point in Cover(ledger, periods))
        {
            total.Add(point.BeatsPerMinute, (point.End - point.Start).Ticks);
        }

        return total.ToSummary(periods.Sum(static period => (period.End - period.Start).Ticks));
    }

    /// <summary>
    /// Gives the covered intervals of a workout in time order, by the same rules as <see cref="Calculate"/>. A chart
    /// draws them, so it never bridges an interval that the summary does not count.
    /// </summary>
    /// <param name="session">The workout. Its active periods limit the intervals.</param>
    /// <param name="ledger">The heart rate ledger of the workout, in the order of receipt.</param>
    /// <param name="now">The end of an active period that has not ended.</param>
    /// <returns>The covered intervals. Each has a strictly positive length, and none overlaps the one before.</returns>
    public static IReadOnlyList<HeartRatePoint> Intervals(WorkoutSession session, IReadOnlyList<HeartRateEntry> ledger, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(ledger);
        return [.. Cover(ledger, Spans(session, now))];
    }

    private static ActiveSpan[] Spans(WorkoutSession session, DateTimeOffset now)
    {
        return [.. session.ActivePeriods.Select(period => new ActiveSpan(period.Start, period.End ?? now)).Where(static period => period.End > period.Start)];
    }

    private static IEnumerable<HeartRatePoint> Cover(IReadOnlyList<HeartRateEntry> ledger, ActiveSpan[] periods)
    {
        DateTimeOffset coveredUntil = DateTimeOffset.MinValue;
        for (int index = 0; index < ledger.Count; index++)
        {
            if (TryCover(ledger, index, periods, coveredUntil, out DateTimeOffset start, out DateTimeOffset end))
            {
                yield return new HeartRatePoint(start, end, ledger[index].BeatsPerMinute!.Value);
                coveredUntil = end;
            }
        }
    }

    /// <summary>Tells if an entry is a valid sample: a value from 20 to 300 bpm, and no report of missing skin contact.</summary>
    /// <param name="entry">The ledger entry.</param>
    /// <returns>True for a valid sample.</returns>
    public static bool IsValid(HeartRateEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry is { Kind: HeartRateEntryKind.Sample, BeatsPerMinute: >= LOWEST_VALID_BPM and <= HIGHEST_VALID_BPM }
            && entry.Contact != SensorContact.NotDetected;
    }

    /// <summary>Finds the interval that a ledger entry covers, after the time that the entries before it covered.</summary>
    /// <param name="ledger">The ledger.</param>
    /// <param name="index">The position of the entry.</param>
    /// <param name="periods">The active periods.</param>
    /// <param name="coveredUntil">The end of the covered time so far.</param>
    /// <param name="start">The start of the interval.</param>
    /// <param name="end">The end of the interval.</param>
    /// <returns>True when the entry is a valid sample that covers a strictly positive interval.</returns>
    private static bool TryCover(IReadOnlyList<HeartRateEntry> ledger, int index, ActiveSpan[] periods, DateTimeOffset coveredUntil, out DateTimeOffset start, out DateTimeOffset end)
    {
        DateTimeOffset at = ledger[index].Receipt.Utc;
        ActiveSpan? period = IsValid(ledger[index]) ? Array.Find(periods, candidate => at >= candidate.Start && at < candidate.End) : null;
        start = Max(at, coveredUntil);
        end = period is null ? start : Min(at + s_longestSample, period.End);
        if (index + 1 < ledger.Count)
        {
            end = Min(end, ledger[index + 1].Receipt.Utc);
        }

        return end > start;
    }

    private static DateTimeOffset Min(DateTimeOffset left, DateTimeOffset right)
    {
        return left <= right ? left : right;
    }

    private static DateTimeOffset Max(DateTimeOffset left, DateTimeOffset right)
    {
        return left >= right ? left : right;
    }

    /// <summary>An active period with its end.</summary>
    /// <param name="Start">The start.</param>
    /// <param name="End">The end, or the time of the calculation for a period that has not ended.</param>
    private sealed record ActiveSpan(DateTimeOffset Start, DateTimeOffset End);

    /// <summary>Adds the covered intervals of a workout.</summary>
    /// <param name="zones">The zone snapshot.</param>
    private sealed class Accumulator(ZoneSnapshot zones)
    {
        private readonly long[] _zoneTicks = new long[ZoneSettings.ZoneCount];
        private long _covered;
        private decimal _weighted;
        private int? _peak;
        private long _outOfRange;

        /// <summary>Adds a covered interval.</summary>
        /// <param name="beatsPerMinute">The heart rate of the interval.</param>
        /// <param name="ticks">The length of the interval.</param>
        public void Add(int beatsPerMinute, long ticks)
        {
            _covered += ticks;
            _weighted += (decimal)beatsPerMinute * ticks;
            _peak = Math.Max(_peak ?? beatsPerMinute, beatsPerMinute);
            if (zones.ZoneOf(beatsPerMinute) is { } zone)
            {
                _zoneTicks[zone - 1] += ticks;
            }
            else
            {
                _outOfRange += ticks;
            }
        }

        /// <summary>Gives the summary.</summary>
        /// <param name="eligible">The eligible time in ticks.</param>
        /// <returns>The summary.</returns>
        public HeartRateSummary ToSummary(long eligible)
        {
            ZoneState state = ZoneState.Calculated;
            if (!zones.IsConfigured)
            {
                state = ZoneState.NotConfigured;
            }
            else if (_covered == 0)
            {
                state = ZoneState.Unavailable;
            }

            ZoneTimes times = new(
                state,
                [.. _zoneTicks.Select(ticks => state == ZoneState.Calculated ? TimeSpan.FromTicks(ticks) : TimeSpan.Zero)],
                state == ZoneState.NotConfigured ? TimeSpan.Zero : TimeSpan.FromTicks(_outOfRange));
            return new HeartRateSummary(
                TimeSpan.FromTicks(eligible),
                TimeSpan.FromTicks(_covered),
                eligible == 0 ? 0m : _covered * 100m / eligible,
                _covered == 0 ? null : _weighted / _covered,
                _covered == 0 ? null : _peak,
                times);
        }
    }
}
