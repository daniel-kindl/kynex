using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Theme;

/// <summary>
/// Text contrast at least 4.5:1, and non-text state and focus at least 3:1 (WCAG 2.2 AA).
/// Each pair is a foreground and a background that a Kynex style uses.
/// </summary>
public sealed class TokenContrastTests
{
    private const double TEXT = 4.5;
    private const double NON_TEXT = 3.0;

    [Theory]
    [InlineData("TextPrimaryColor", "CanvasColor")]
    [InlineData("TextPrimaryColor", "SurfaceColor")]
    [InlineData("TextPrimaryColor", "SurfaceRaisedColor")]
    [InlineData("TextPrimaryColor", "SurfacePressedColor")]
    [InlineData("TextSecondaryColor", "CanvasColor")]
    [InlineData("TextSecondaryColor", "SurfaceColor")]
    [InlineData("TextSecondaryColor", "SurfaceRaisedColor")]
    [InlineData("OnActionColor", "ActionColor")]
    [InlineData("OnActionColor", "ActionPressedColor")]
    [InlineData("ActionColor", "CanvasColor")]
    [InlineData("ActionColor", "SurfaceColor")]
    [InlineData("OnDangerColor", "DangerColor")]
    [InlineData("DangerTextColor", "CanvasColor")]
    [InlineData("DangerTextColor", "SurfaceColor")]
    [InlineData("DangerTextColor", "SurfaceRaisedColor")]
    public Task TextMeetsTheTextContrast(string foreground, string background)
    {
        return Ui.RunAsync(() =>
        {
            double ratio = Contrast.Ratio(Resources.Color(foreground), Resources.Color(background));

            Assert.True(ratio >= TEXT, string.Create(CultureInfo.InvariantCulture, $"{foreground} on {background} is {ratio:F2}:1."));
        });
    }

    [Theory]
    [InlineData("FocusColor", "CanvasColor")]
    [InlineData("FocusColor", "SurfaceColor")]
    [InlineData("FocusColor", "SurfaceRaisedColor")]
    [InlineData("ControlBorderColor", "CanvasColor")]
    [InlineData("ControlBorderColor", "SurfaceColor")]
    [InlineData("ActionColor", "SurfaceRaisedColor")]
    [InlineData("ActionColor", "SurfacePressedColor")]
    [InlineData("SuccessColor", "SurfaceColor")]
    [InlineData("WarningColor", "SurfaceColor")]
    [InlineData("DangerColor", "CanvasColor")]
    [InlineData("DangerColor", "SurfaceColor")]
    [InlineData("Zone1Color", "CanvasColor")]
    [InlineData("Zone2Color", "CanvasColor")]
    [InlineData("Zone3Color", "CanvasColor")]
    [InlineData("Zone4Color", "CanvasColor")]
    [InlineData("Zone5Color", "CanvasColor")]
    [InlineData("Zone1Color", "SurfaceColor")]
    [InlineData("Zone2Color", "SurfaceColor")]
    [InlineData("Zone3Color", "SurfaceColor")]
    [InlineData("Zone4Color", "SurfaceColor")]
    [InlineData("Zone5Color", "SurfaceColor")]
    public Task StateAndFocusMeetTheNonTextContrast(string foreground, string background)
    {
        return Ui.RunAsync(() =>
        {
            double ratio = Contrast.Ratio(Resources.Color(foreground), Resources.Color(background));

            Assert.True(ratio >= NON_TEXT, string.Create(CultureInfo.InvariantCulture, $"{foreground} on {background} is {ratio:F2}:1."));
        });
    }

    /// <summary>The heart rate line of a chart keeps 3:1 on each zone band, which the chart draws at reduced strength.</summary>
    /// <param name="zone">The zone of the band.</param>
    /// <returns>The test.</returns>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public Task TheChartLineMeetsTheNonTextContrastOnEachBand(int zone)
    {
        return Ui.RunAsync(() =>
        {
            Color band = Blend(Resources.Color(string.Create(CultureInfo.InvariantCulture, $"Zone{zone}Color")), Resources.Color("CanvasColor"), HeartRateChart.BandOpacity);
            double ratio = Contrast.Ratio(Resources.Color("TextPrimaryColor"), band);

            Assert.True(ratio >= NON_TEXT, string.Create(CultureInfo.InvariantCulture, $"The line on band {zone} is {ratio:F2}:1."));
        });
    }

    /// <summary>The five zones are five hues, so no two zones share a color with a status color.</summary>
    /// <returns>The test.</returns>
    [Fact]
    public Task EachZoneHasItsOwnColor()
    {
        return Ui.RunAsync(() =>
        {
            string[] keys = ["Zone1Color", "Zone2Color", "Zone3Color", "Zone4Color", "Zone5Color", "SuccessColor", "WarningColor", "DangerColor", "ActionColor"];
            Color[] colors = [.. keys.Select(Resources.Color)];

            Assert.Equal(colors.Length, colors.Distinct().Count());
        });
    }

    private static Color Blend(Color top, Color bottom, double opacity)
    {
        return Color.FromRgb(Mix(top.R, bottom.R, opacity), Mix(top.G, bottom.G, opacity), Mix(top.B, bottom.B, opacity));
    }

    private static byte Mix(byte top, byte bottom, double opacity)
    {
        return (byte)Math.Round((top * opacity) + (bottom * (1 - opacity)), MidpointRounding.AwayFromZero);
    }
}
