using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R11: the axis of a time has steps that are round on a clock.</summary>
public sealed class ChartTimeScaleTests
{
    [Theory]
    [InlineData(351, 372, new double[] { 350, 360, 370, 380 })]
    [InlineData(1500, 3000, new double[] { 1200, 1800, 2400, 3000 })]
    [InlineData(2700, 2700, new double[] { 2699, 2700, 2701 })]
    [InlineData(0, 40000, new double[] { 0, 14400, 28800, 43200 })]
    public void TheStepsAreRoundTimes(double low, double high, double[] expected)
    {
        Assert.Equal(expected, ChartScale.TimeTicks(low, high));
    }
}
