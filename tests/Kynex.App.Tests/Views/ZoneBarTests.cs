using System.Globalization;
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

    [Fact]
    public void TheRingDoesNotTouchItsStep()
    {
        Rect step = ZoneBar.StepArea(3, 288);
        Rect ring = ZoneBar.RingBounds(3, 288);

        Assert.True(ring.Left < step.Left && ring.Right > step.Right && ring.Top < step.Top && ring.Bottom > step.Bottom);
    }
}
