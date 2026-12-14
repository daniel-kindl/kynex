using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Theme;

/// <summary>
/// AC-060 and AC-061: the circle of a radio button and the box of a check box stay on the center line of the first line
/// of their label at each font setting, also when the label wraps (issue #129). A chip on Progress holds its label in its
/// target.
/// </summary>
public sealed class GlyphAlignmentTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheRadioCircleAndTheCheckBoxAreCenteredOnTheFirstLineOfTheirLabels(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            RadioButton radio = new() { Content = new TextBlock { Text = "Merge: keep the workouts on this phone and add the workouts of the backup", TextWrapping = TextWrapping.Wrap } };
            CheckBox check = new() { Content = new TextBlock { Text = "Save the backup file without a password, so anyone with the file can read it", TextWrapping = TextWrapping.Wrap } };
            StackPanel root = new() { Children = { radio, check } };
            App.Theme.TextScale.Apply(root, size => size * textScale);
            Window window = new() { Width = UiTree.NARROW, Height = 640, Content = root };
            window.Show();
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.True(((TextBlock)radio.Content!).TextLayout.TextLines.Count > 1, "The radio label does not wrap.");
            Assert.True(((TextBlock)check.Content!).TextLayout.TextLines.Count > 1, "The check box label does not wrap.");
            Ellipse circle = radio.GetVisualDescendants().OfType<Ellipse>().First(static ellipse => string.Equals(ellipse.Name, "OuterEllipse", StringComparison.Ordinal));
            Border box = check.GetVisualDescendants().OfType<Border>().First(static border => string.Equals(border.Name, "NormalRectangle", StringComparison.Ordinal));
            AssertCentered(window, circle, (TextBlock)radio.Content!);
            AssertCentered(window, box, (TextBlock)check.Content!);

            // The label line is 1.25 × the body font, and the glyph box is at least the target size.
            double line = 20 * textScale;
            AssertNear(line, ((TextBlock)radio.Content!).TextLayout.TextLines[0].Height, "radio label line");
            AssertNear(line, ((TextBlock)check.Content!).TextLayout.TextLines[0].Height, "check box label line");
            AssertNear(Math.Max(48, line), circle.GetVisualParent()!.Bounds.Height, "radio glyph box");
            AssertNear(Math.Max(48, line), box.GetVisualParent()!.Bounds.Height, "check box glyph box");
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheChipsOnProgressHoldTheirLabelInATargetOfAtLeast48Dp(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            RadioButton choice = ProgressPage.Find<RadioButton>(window, UiTree.Text("PeriodTwelveWeeks"));
            TextBlock label = (TextBlock)choice.Content!;
            Point top = label.TranslatePoint(new Point(0, 0), choice) ?? throw new InvalidOperationException("The label has no position.");

            Assert.True(choice.Bounds.Height >= 48, string.Create(CultureInfo.InvariantCulture, $"The chip is {choice.Bounds.Height} high."));
            Assert.True(top.X > 0 && top.Y > 0, "The label starts outside the chip.");
            Assert.True(top.X + label.Bounds.Width < choice.Bounds.Width && top.Y + label.Bounds.Height < choice.Bounds.Height, "The label ends outside the chip.");
            AssertNear(choice.Bounds.Height / 2, top.Y + (label.Bounds.Height / 2), "label center");
        });
    }

    [Fact]
    public Task TheLineHeightFollowsTheScaledBodyFontOnANonLinearCurve()
    {
        return Ui.RunAsync(static () =>
        {
            StackPanel root = new();
            App.Theme.TextScale.Apply(root, static size => size + 10);

            AssertNear(26, (double)root.Resources["BodyFontSize"]!, "body font");
            AssertNear(32.5, (double)root.Resources["BodyLineHeight"]!, "body line");
            AssertNear(48, (double)root.Resources["RadioButtonMinHeight"]!, "radio glyph box");
            Assert.Equal(new Thickness(8, 7.75, 0, 0), (Thickness)root.Resources["ChoiceLabelPadding"]!);
        });
    }

    private static void AssertNear(double expected, double actual, string what)
    {
        Assert.True(Math.Abs(expected - actual) < 0.05, string.Create(CultureInfo.InvariantCulture, $"The {what} is {actual}, not {expected}."));
    }

    private static void AssertCentered(Window window, Control glyph, TextBlock label)
    {
        double glyphCenter = Center(window, glyph);
        Point top = label.TranslatePoint(new Point(0, 0), window) ?? throw new InvalidOperationException("The label has no position.");
        double labelCenter = top.Y + (label.TextLayout.TextLines[0].Height / 2);
        Assert.True(Math.Abs(glyphCenter - labelCenter) < 1, string.Create(CultureInfo.InvariantCulture, $"The glyph center {glyphCenter} is not on the center of the first label line {labelCenter}."));
    }

    private static double Center(Window window, Control control)
    {
        Point center = control.TranslatePoint(new Point(0, control.Bounds.Height / 2), window) ?? throw new InvalidOperationException("The control has no position.");
        return center.Y;
    }
}
