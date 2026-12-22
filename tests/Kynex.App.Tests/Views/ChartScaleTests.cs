using System.Collections.Generic;
using System.Linq;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>The value axis of the exercise chart has round values that enclose each value, and none below zero.</summary>
public sealed class ChartScaleTests
{
    [Theory]
    [InlineData(100, 140, new double[] { 100, 120, 140 })]
    [InlineData(101.5, 122.5, new double[] { 100, 110, 120, 130 })]
    [InlineData(1050, 4980, new double[] { 0, 2000, 4000, 6000 })]
    [InlineData(100, 100, new double[] { 99, 100, 101 })]
    [InlineData(102.5, 102.5, new double[] { 102, 103 })]
    [InlineData(0, 0, new double[] { 0, 1 })]
    [InlineData(5, 7, new double[] { 5, 6, 7 })]
    public void TheTicksAreRoundAndEncloseTheValues(double low, double high, double[] expected)
    {
        IReadOnlyList<double> ticks = ChartScale.Ticks(low, high);

        Assert.Equal(expected, ticks);
        Assert.True(ticks[0] <= low && ticks[^1] >= high);
    }

    [Fact]
    public void AWideRangeStaysReadable()
    {
        Assert.InRange(ChartScale.Ticks(12, 98_700).Count, 2, 5);
        Assert.All(Enumerable.Range(1, 500), static high => Assert.InRange(ChartScale.Ticks(0, high).Count, 2, 5));
    }
}
