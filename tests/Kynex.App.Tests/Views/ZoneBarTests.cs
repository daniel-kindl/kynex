using System.Globalization;
using System.Linq;
using Avalonia;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>The ring of the current zone and the marker stay inside the bar, at any zone and width.</summary>
public sealed class ZoneBarTests
{
    [Theory]
    [InlineData(1, 288)]
    [InlineData(3, 288)]
    [InlineData(5, 288)]
    [InlineData(1, 120)]
    [InlineData(5, 120)]
    public void TheRingStaysInsideTheBar(int zone, double width)
    {
        Rect ring = ZoneBar.RingBounds(zone, width);

        Assert.True(ring.Left >= 0 && ring.Right <= width && ring.Top >= 0, string.Create(CultureInfo.InvariantCulture, $"Ring {ring} in width {width}."));
    }

    [Theory]
    [InlineData(1, 0, 288)]
    [InlineData(5, 1, 288)]
    [InlineData(1, 0, 120)]
    [InlineData(5, 1, 120)]
    public void TheMarkerStaysInsideTheBar(int zone, double within, double width)
    {
        double x = ZoneBar.MarkerX(zone, within, width);

        Assert.True(x >= ZoneBar.MarkerHalfWidth && x + ZoneBar.MarkerHalfWidth <= width, string.Create(CultureInfo.InvariantCulture, $"Marker at {x} in width {width}."));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void TheRingKeepsAGapToItsStep(int zone)
    {
        Rect step = ZoneBar.StepArea(zone, 288);
        Rect inner = ZoneBar.RingInnerEdge(zone, 288);

        Assert.True(step.Left - inner.Left >= 2 && inner.Right - step.Right >= 2 && step.Top - inner.Top >= 2 && inner.Bottom - step.Bottom >= 2, $"Step {step}, ring {inner}.");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void TheLargeBarHas20DpSegmentsAndA32DpCurrentSegmentOnOneBaseline(int current)
    {
        Rect[] steps = [.. Enumerable.Range(1, 5).Select(zone => ZoneBar.StepArea(zone, 288, large: true, current))];

        for (int zone = 1; zone <= 5; zone++)
        {
            Assert.Equal(zone == current ? 32 : 20, steps[zone - 1].Height);
            Assert.Equal(steps[0].Bottom, steps[zone - 1].Bottom, 3);
        }
    }

    [Theory]
    [InlineData(1, 288)]
    [InlineData(3, 288)]
    [InlineData(5, 288)]
    [InlineData(5, 120)]
    public void TheRingAndTheMarkerOfTheLargeBarStayInsideTheBarWithAGapToTheSegment(int zone, double width)
    {
        Rect ring = ZoneBar.RingBounds(zone, width, large: true);
        Rect inner = ZoneBar.RingInnerEdge(zone, width, large: true);
        Rect step = ZoneBar.StepArea(zone, width, large: true, zone);
        double marker = ZoneBar.MarkerX(zone, within: 0.5, width, large: true);

        Assert.True(ring.Left >= 0 && ring.Right <= width && ring.Top >= 0, "The ring of the large bar leaves the bar.");
        Assert.True(step.Left - inner.Left >= 2 && inner.Right - step.Right >= 2 && step.Top - inner.Top >= 2 && inner.Bottom - step.Bottom >= 2, "The ring of the large bar has no gap to its segment.");
        Assert.True(marker >= ZoneBar.MarkerHalfWidth && marker + ZoneBar.MarkerHalfWidth <= width, "The marker of the large bar leaves the bar.");
    }

    [Fact]
    public void TheLargeBarIsTallerThanTheSmallBarAndTheSmallBarKeepsItsSteps()
    {
        Assert.Equal(10, ZoneBar.StepArea(3, 288).Height);
        Assert.Equal(10, ZoneBar.StepArea(3, 288, large: false, current: 3).Height);
        Assert.True(ZoneBar.StepArea(3, 288, large: true, current: 3).Height > 10);
    }
}
