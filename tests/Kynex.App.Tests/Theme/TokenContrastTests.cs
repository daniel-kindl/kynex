using System.Globalization;
using System.Threading.Tasks;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Theme;

/// <summary>
/// AC-060: text contrast at least 4.5:1, and non-text state and focus at least 3:1 (WCAG 2.2 AA).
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
    public Task StateAndFocusMeetTheNonTextContrast(string foreground, string background)
    {
        return Ui.RunAsync(() =>
        {
            double ratio = Contrast.Ratio(Resources.Color(foreground), Resources.Color(background));

            Assert.True(ratio >= NON_TEXT, string.Create(CultureInfo.InvariantCulture, $"{foreground} on {background} is {ratio:F2}:1."));
        });
    }
}
