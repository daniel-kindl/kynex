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
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Theme;

/// <summary>
/// AC-060 and AC-061: the circle of a radio button and the box of a check box stay on the center line of the first line
/// of their label at each font setting, also when the label wraps (issue #129).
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
            AssertCentered(window, radio.GetVisualDescendants().OfType<Ellipse>().First(static ellipse => string.Equals(ellipse.Name, "OuterEllipse", StringComparison.Ordinal)), (TextBlock)radio.Content!);
            AssertCentered(window, check.GetVisualDescendants().OfType<Border>().First(static border => string.Equals(border.Name, "NormalRectangle", StringComparison.Ordinal)), (TextBlock)check.Content!);
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheChoicesOnProgressHaveTheirMarkOnTheCenterLineOfTheirLabels(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            RadioButton choice = ProgressPage.Find<RadioButton>(window, UiTree.Text("PeriodTwelveWeeks"));
            AssertCentered(window, choice.GetVisualDescendants().OfType<RadioGlyph>().Single(), (TextBlock)choice.Content!);
        });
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
