using System;
using System.Linq;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Progress;

/// <summary>
/// HR-001, R15: coverage, time-weighted average, peak and zone seconds from the heart rate ledger. The
/// fixtures HR-F01 to HR-F06 are from the specification. Each expected value is a literal that the test states.
/// </summary>
public sealed class HeartRateMetricsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 2, 18, 0, 0, TimeSpan.FromHours(1));
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");
    private static readonly HeartRateSensor s_watch = new("10:20:30:40:50:60", "Watch");

    /// <summary>A snapshot with a maximum of 200 bpm: zones from 100, 120, 140, 160 and 180 bpm up to 200 bpm.</summary>
    private static readonly ZoneSnapshot s_zones = ZoneSnapshot.Freeze(Settings(age: null, maximum: 200));

    [Fact]
    public void HrF01ConstantHeartRateAtOneHertzWithAnEndpointCoversTenSeconds()
    {
        WorkoutSession session = Completed(0, 10);
        HeartRateEntry[] ledger = [.. Enumerable.Range(0, 10).Select(static second => Sample(second, 120))];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(10));

        Assert.Equal(TimeSpan.FromSeconds(10), summary.Eligible);
        Assert.Equal(TimeSpan.FromSeconds(10), summary.Covered);
        Assert.Equal(100m, summary.CoveragePercent);
        Assert.Equal(120m, summary.AverageBpm);
        Assert.Equal(120, summary.RoundedAverageBpm);
        Assert.Equal(120, summary.PeakBpm);
    }

    [Fact]
    public void HrF01TheExplicitNextSampleEndsTheLastInterval()
    {
        WorkoutSession session = Completed(0, 30);
        HeartRateEntry[] ledger = [.. Enumerable.Range(0, 11).Select(static second => Sample(second, 120)), Event(HeartRateEntryKind.Stopped, 10)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(30));

        Assert.Equal(TimeSpan.FromSeconds(10), summary.Covered);
        Assert.Equal(TimeSpan.FromSeconds(30), summary.Eligible);
    }

    [Fact]
    public void HrF02ASampleWithNoNextSampleCoversFiveSecondsNotTen()
    {
        WorkoutSession session = Completed(0, 10);
        HeartRateEntry[] ledger = [Sample(0, 100), Sample(10, 100)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(10));

        Assert.Equal(TimeSpan.FromSeconds(5), summary.Covered);
        Assert.Equal(50m, summary.CoveragePercent);
        Assert.Equal(TimeSpan.FromSeconds(5), summary.Zones.Durations[0]);
    }

    [Fact]
    public void HrF02BothSamplesInsideCoverFiveSecondsEach()
    {
        WorkoutSession session = Completed(0, 20);
        HeartRateEntry[] ledger = [Sample(0, 100), Sample(10, 140)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(20));

        Assert.Equal(TimeSpan.FromSeconds(10), summary.Covered);
        Assert.Equal(50m, summary.CoveragePercent);
        Assert.Equal(120m, summary.AverageBpm);
    }

    [Fact]
    public void HrF03ADisconnectAtThreeSecondsEndsThePriorObservation()
    {
        WorkoutSession session = Completed(0, 10);
        HeartRateEntry[] ledger = [Sample(0, 110), Event(HeartRateEntryKind.Disconnected, 3), Event(HeartRateEntryKind.Reconnecting, 3)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(10));

        Assert.Equal(TimeSpan.FromSeconds(3), summary.Covered);
        Assert.Equal(30m, summary.CoveragePercent);
        Assert.Equal(110, summary.PeakBpm);
    }

    [Fact]
    public void HrF04APauseFromFourToSevenSecondsHasNoActiveCoverage()
    {
        WorkoutSession session = WithPause(0, 4, 7, 10);
        HeartRateEntry[] ledger = [.. Enumerable.Range(0, 10).Select(second => Sample(second, second is >= 4 and < 7 ? 190 : 130))];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(10));

        Assert.Equal(TimeSpan.FromSeconds(7), summary.Eligible);
        Assert.Equal(TimeSpan.FromSeconds(7), summary.Covered);
        Assert.Equal(100m, summary.CoveragePercent);
        Assert.Equal(130m, summary.AverageBpm);
        Assert.Equal(130, summary.PeakBpm);
        Assert.Equal(TimeSpan.Zero, summary.Zones.Durations[4]);
    }

    [Fact]
    public void HrF04ASampleBeforeThePauseStopsAtThePauseAndASampleInThePauseDoesNotReachThePeriodAfterIt()
    {
        WorkoutSession session = WithPause(0, 4, 7, 10);
        HeartRateEntry[] ledger = [Sample(3, 130), Sample(6, 150)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(10));

        Assert.Equal(TimeSpan.FromSeconds(1), summary.Covered);
        Assert.Equal(130, summary.PeakBpm);
    }

    [Fact]
    public void HrF05TwoSamplesWithTheSameTimestampAreNotCountedTwice()
    {
        WorkoutSession session = Completed(0, 2);
        HeartRateEntry[] ledger = [Sample(0, 160), Sample(0, 100)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(2));

        Assert.Equal(TimeSpan.FromSeconds(2), summary.Covered);
        Assert.Equal(100m, summary.AverageBpm);
        Assert.Equal(100, summary.PeakBpm);
        Assert.Equal(TimeSpan.FromSeconds(2), summary.Zones.Durations[0]);
        Assert.Equal(TimeSpan.Zero, summary.Zones.Durations[3]);
    }

    [Fact]
    public void HrF06NoSamplesGiveZeroCoverageAndUnavailableAverageAndPeakAndZones()
    {
        WorkoutSession session = Completed(0, 10);

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, [], s_zones, Second(10));

        Assert.Equal(TimeSpan.FromSeconds(10), summary.Eligible);
        Assert.Equal(TimeSpan.Zero, summary.Covered);
        Assert.Equal(0m, summary.CoveragePercent);
        Assert.False(summary.IsAvailable);
        Assert.Null(summary.AverageBpm);
        Assert.Null(summary.RoundedAverageBpm);
        Assert.Null(summary.PeakBpm);
        Assert.Equal(ZoneState.Unavailable, summary.Zones.State);
    }

    [Fact]
    public void MissingSamplesLowerTheCoverageAndAddNoZeroToTheAverage()
    {
        WorkoutSession session = Completed(0, 60);
        HeartRateEntry[] ledger = [Sample(0, 150), Sample(1, 150), Event(HeartRateEntryKind.Stale, 6), Sample(40, 150)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(60));

        Assert.Equal(TimeSpan.FromSeconds(11), summary.Covered);
        Assert.Equal(150m, summary.AverageBpm);
        Assert.Equal(1100m / 60m, summary.CoveragePercent);
    }

    [Fact]
    public void IrregularSamplesGiveATimeWeightedAverage()
    {
        WorkoutSession session = Completed(0, 15);
        HeartRateEntry[] ledger = [Sample(0, 100), Sample(2, 110), Sample(9, 120), Sample(12, 130)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(15));

        // [0, 2) at 100, [2, 7) at 110, [9, 12) at 120 and [12, 15) at 130: 1500 bpm x s in 13 s.
        Assert.Equal(TimeSpan.FromSeconds(13), summary.Covered);
        Assert.Equal(1500m / 13m, summary.AverageBpm);
        Assert.Equal(115, summary.RoundedAverageBpm);
        Assert.Equal(130, summary.PeakBpm);
    }

    [Fact]
    public void TheDisplayedAverageRoundsHalfAwayFromZero()
    {
        WorkoutSession session = Completed(0, 2);
        HeartRateEntry[] ledger = [Sample(0, 120), Sample(1, 121)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(2));

        Assert.Equal(120.5m, summary.AverageBpm);
        Assert.Equal(121, summary.RoundedAverageBpm);
    }

    [Fact]
    public void EachSensorEventEndsTheSampleBeforeIt()
    {
        WorkoutSession session = Completed(0, 30);
        HeartRateEntry[] ledger =
        [
            Sample(0, 100),
            Event(HeartRateEntryKind.SourceChanged, 1),
            Sample(2, 100, s_watch),
            Event(HeartRateEntryKind.Interrupted, 4),
            Sample(10, 100, s_watch),
            Event(HeartRateEntryKind.PermissionDenied, 11),
            Sample(20, 100, s_watch),
            Event(HeartRateEntryKind.BluetoothOff, 22),
        ];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(30));

        Assert.Equal(TimeSpan.FromSeconds(6), summary.Covered);
    }

    [Fact]
    public void ANewSensorSampleEndsTheSampleOfTheOldSensor()
    {
        WorkoutSession session = Completed(0, 10);
        HeartRateEntry[] ledger = [Sample(0, 100), Sample(2, 140, s_watch)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(10));

        Assert.Equal(TimeSpan.FromSeconds(7), summary.Covered);
        Assert.Equal(TimeSpan.FromSeconds(2), summary.Zones.Durations[0]);
        Assert.Equal(TimeSpan.FromSeconds(5), summary.Zones.Durations[2]);
    }

    [Fact]
    public void AnInvalidValueAndNoSkinContactCoverNothingAndEndTheSampleBeforeThem()
    {
        WorkoutSession session = Completed(0, 30);
        HeartRateEntry[] ledger =
        [
            Sample(0, 100),
            Sample(2, 0),
            Sample(4, 301),
            Sample(6, 19),
            Sample(8, 140, s_strap, SensorContact.NotDetected),
            Sample(10, 300),
            Sample(12, 20, s_strap, SensorContact.NotSupported),
        ];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(30));

        // [0, 2) at 100, [10, 12) at 300 and [12, 17) at 20.
        Assert.Equal(TimeSpan.FromSeconds(9), summary.Covered);
        Assert.Equal(300, summary.PeakBpm);
        Assert.Equal(TimeSpan.FromSeconds(7), summary.Zones.OutOfRange);
    }

    [Fact]
    public void ZoneBoundariesAreHalfOpenAndTheTopZoneIncludesItsTop()
    {
        WorkoutSession session = Completed(0, 10);
        int[] values = [99, 100, 119, 120, 139, 140, 179, 180, 200, 201];
        HeartRateEntry[] ledger = [.. values.Select(static (value, second) => Sample(second, value))];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(10));

        Assert.Equal(ZoneState.Calculated, summary.Zones.State);
        Assert.Equal([2, 2, 1, 1, 2], summary.Zones.Durations.Select(static duration => (int)duration.TotalSeconds));
        Assert.Equal(TimeSpan.FromSeconds(2), summary.Zones.OutOfRange);
        Assert.Equal(TimeSpan.FromSeconds(10), summary.Covered);
        Assert.Equal(201, summary.PeakBpm);
    }

    [Fact]
    public void ASnapshotThatIsNotConfiguredGivesNotConfiguredZonesAndKeepsTheOtherValues()
    {
        WorkoutSession session = Completed(0, 10);
        HeartRateEntry[] ledger = [Sample(0, 150), Sample(1, 150)];

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, ledger, ZoneSnapshot.NotConfigured, Second(10));

        Assert.Equal(ZoneState.NotConfigured, summary.Zones.State);
        Assert.Equal(TimeSpan.FromSeconds(6), summary.Covered);
        Assert.Equal(150, summary.PeakBpm);
        Assert.Equal(150m, summary.AverageBpm);
    }

    [Fact]
    public void AnOpenWorkoutCountsUpToNow()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(T0));

        HeartRateSummary summary = HeartRateMetrics.Calculate(session, [Sample(0, 120), Sample(1, 120)], s_zones, Second(4));

        Assert.Equal(TimeSpan.FromSeconds(4), summary.Eligible);
        Assert.Equal(TimeSpan.FromSeconds(4), summary.Covered);
    }

    [Fact]
    public void TheCalculationNeverChangesTheLedger()
    {
        WorkoutSession session = Completed(0, 10);
        HeartRateEntry[] ledger = [Sample(0, 120), Event(HeartRateEntryKind.Disconnected, 3)];
        HeartRateEntry[] before = [.. ledger];

        _ = HeartRateMetrics.Calculate(session, ledger, s_zones, Second(10));

        Assert.Equal(before, ledger);
    }

    [Fact]
    public void TheIntervalsStopAtADisconnectSoAChartNeverBridgesTheGap()
    {
        WorkoutSession session = Completed(0, 20);
        HeartRateEntry[] ledger = [Sample(0, 110), Sample(1, 112), Event(HeartRateEntryKind.Disconnected, 2), Sample(12, 130)];

        HeartRatePoint[] intervals = [.. HeartRateMetrics.Intervals(session, ledger, Second(20))];

        Assert.Equal(
            [new HeartRatePoint(Second(0), Second(1), 110), new HeartRatePoint(Second(1), Second(2), 112), new HeartRatePoint(Second(12), Second(17), 130)],
            intervals);
    }

    [Fact]
    public void TheIntervalsLeaveOutAPause()
    {
        WorkoutSession session = WithPause(0, 4, 7, 10);
        HeartRateEntry[] ledger = [.. Enumerable.Range(0, 10).Select(static second => Sample(second, 130))];

        HeartRatePoint[] intervals = [.. HeartRateMetrics.Intervals(session, ledger, Second(10))];

        Assert.DoesNotContain(intervals, static point => point.Start < Second(7) && point.End > Second(4));
        Assert.Equal(Second(4), intervals[3].End);
        Assert.Equal(Second(7), intervals[4].Start);
    }

    [Fact]
    public void TheIntervalsCoverTheSameTimeAsTheSummary()
    {
        WorkoutSession session = Completed(0, 30);
        HeartRateEntry[] ledger = [Sample(0, 100), Sample(10, 140), Event(HeartRateEntryKind.Stale, 12), Sample(20, 150), Sample(21, 0)];

        TimeSpan covered = HeartRateMetrics.Intervals(session, ledger, Second(30)).Aggregate(TimeSpan.Zero, static (sum, point) => sum + (point.End - point.Start));

        Assert.Equal(HeartRateMetrics.Calculate(session, ledger, s_zones, Second(30)).Covered, covered);
    }

    private static ZoneSettings Settings(int? age, int? maximum)
    {
        Assert.True(ZoneSettings.TryCreate(age, maximum, ZoneSettings.DefaultPercents, out ZoneSettings? settings));
        return settings;
    }

    private static DateTimeOffset Second(int second)
    {
        return T0.AddSeconds(second);
    }

    private static WorkoutSession Completed(int start, int end)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(Second(start)));
        Assert.Equal(SessionChange.Applied, session.Complete(Second(end)));
        return session;
    }

    private static WorkoutSession WithPause(int start, int pause, int resume, int end)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(Second(start)));
        Assert.Equal(SessionChange.Applied, session.Pause(Second(pause)));
        Assert.Equal(SessionChange.Applied, session.Resume(Second(resume)));
        Assert.Equal(SessionChange.Applied, session.Complete(Second(end)));
        return session;
    }

    private static HeartRateEntry Sample(int second, int beatsPerMinute)
    {
        return Sample(second, beatsPerMinute, s_strap);
    }

    private static HeartRateEntry Sample(int second, int beatsPerMinute, HeartRateSensor sensor, SensorContact contact = SensorContact.Detected)
    {
        return HeartRateEntry.Sample(sensor, beatsPerMinute, contact, new HeartRateReceipt(Second(second), TimeSpan.FromSeconds(1000 + second)));
    }

    private static HeartRateEntry Event(HeartRateEntryKind kind, int second)
    {
        return HeartRateEntry.Event(kind, s_strap, new HeartRateReceipt(Second(second), TimeSpan.FromSeconds(1000 + second)));
    }
}
