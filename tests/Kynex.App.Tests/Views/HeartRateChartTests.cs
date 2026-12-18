using System;
using Kynex.App.Views;
using Kynex.Core.Progress;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R15 and HR-001 in a chart: each uncovered time is a gap, however short, and the newest value is in range.</summary>
public sealed class HeartRateChartTests
{
    private static readonly DateTimeOffset s_t0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AOneSecondGapIsAGap()
    {
        HeartRatePoint[] points = [new(At(0), At(10), 120), new(At(11), At(20), 125)];
        HeartRateChartData data = new(points, At(0), At(20), [], [], MarksLast: false);

        Assert.Equal([(At(10), At(11))], HeartRateChart.Gaps(data, points));
    }

    [Fact]
    public void TouchingIntervalsAndAFullRangeHaveNoGap()
    {
        HeartRatePoint[] points = [new(At(0), At(10), 120), new(At(10), At(20), 125)];
        HeartRateChartData data = new(points, At(0), At(20), [], [], MarksLast: false);

        Assert.Empty(HeartRateChart.Gaps(data, points));
    }

    [Fact]
    public void ALiveValueAtTheEndOfTheRangeIsVisible()
    {
        HeartRatePoint[] points = [new(At(0), At(20), 120), new(At(20), At(20), 140)];
        HeartRateChartData data = new(points, At(0), At(20), [], [], MarksLast: true);

        Assert.Equal(140, HeartRateChart.Visible(data)[^1].BeatsPerMinute);
    }

    private static DateTimeOffset At(int seconds)
    {
        return s_t0.AddSeconds(seconds);
    }
}
