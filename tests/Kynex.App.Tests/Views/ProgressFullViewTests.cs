using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-064 in a headless window that holds the whole Progress screen: one capture shows the strength chart, the muscle
/// trend, the cardio chart with the outline of a missing value, the zone totals and the zone settings button.
/// </summary>
public sealed class ProgressFullViewTests : IDisposable
{
    /// <summary>A window height that holds the whole Progress screen, so that one capture shows each section.</summary>
    private const double FULL_HEIGHT = 6000;

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 1)]
    [InlineData(UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 2)]
    public Task TheFullScreenShowsEachChartTheMissingValueOutlineAndTheZoneTotals(double width, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            await ProgressWorkouts.RecordAsync(_workspace).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, FULL_HEIGHT, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            ProgressViewModel progress = Assert.IsType<ProgressViewModel>(navigator.Current);
            await progress.CardioSeries[1].SelectCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            string size = string.Create(CultureInfo.InvariantCulture, $"{width:F0}-{textScale * 100:F0}");

            ScrollViewer scroll = UiTree.All<ScrollViewer>(window).First(static viewer => viewer.Content is StackPanel panel && panel.Children.Count > 0 && panel.Children[0] is TextBlock title && string.Equals(title.Text, UiTree.Text("ProgressTitle"), StringComparison.Ordinal));
            double content = ((Control)scroll.Content!).DesiredSize.Height;
            Assert.True(content <= scroll.Viewport.Height, string.Create(CultureInfo.InvariantCulture, $"The content is {content:F0} high, more than the window."));
            Assert.Contains(UiTree.All<Rectangle>(window), static outline => outline.IsEffectivelyVisible && outline.StrokeDashArray is { Count: > 0 });
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("ChartDistanceKilometres"));
            Assert.True(UiTree.Find<TextBlock>(window, progress.CardioChart.MissingText).IsEffectivelyVisible);
            Assert.True(UiTree.Find<TextBlock>(window, progress.MuscleChart.Title).IsEffectivelyVisible);
            Assert.True(UiTree.Find<TextBlock>(window, "Zone 4").IsEffectivelyVisible);
            Assert.True(UiTree.Find<Button>(window, UiTree.Text("EditZones")).IsEffectivelyVisible);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));

            // Show the screen again in a window of the height of the content, so that the capture has no empty space.
            double height = Math.Ceiling(FULL_HEIGHT - scroll.Viewport.Height + content);
            window.Close();
            (Window fitted, Navigator next) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await next.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await Assert.IsType<ProgressViewModel>(next.Current).CardioSeries[1].SelectCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.True(UiTree.Find<Button>(fitted, UiTree.Text("EditZones")).IsEffectivelyVisible);
            Assert.Empty(TargetAudit.ClippedText(fitted));
            Assert.Empty(TextPastTheRightEdge(fitted, width));
            UiTree.Capture(fitted, "Progress-full-" + size);
        });
    }

    [Fact]
    public Task EachGroupOfChoicesHasItsOwnRadioButtonGroup()
    {
        return Ui.RunAsync(async () =>
        {
            await ProgressWorkouts.RecordAsync(_workspace).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.WIDE, FULL_HEIGHT).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            string[] checkedBefore = CheckedChoices(window);
            Assert.Equal([UiTree.Text("PeriodFourWeeks"), "Back squat", UiTree.Text("Muscle.Quadriceps"), UiTree.Text("CardioRunning"), UiTree.Text("SeriesTime")], checkedBefore, StringComparer.Ordinal);

            UiTree.Find<RadioButton>(window, UiTree.Text("Muscle.Glutes")).IsChecked = true;
            UiTree.Settle();

            Assert.Equal([UiTree.Text("PeriodFourWeeks"), "Back squat", UiTree.Text("Muscle.Glutes"), UiTree.Text("CardioRunning"), UiTree.Text("SeriesTime")], CheckedChoices(window), StringComparer.Ordinal);
        });
    }

    /// <summary>Gives the accessible name of each checked radio button, from the top of the screen.</summary>
    /// <param name="window">The window.</param>
    /// <returns>The names.</returns>
    private static string[] CheckedChoices(Window window)
    {
        return [.. UiTree.All<RadioButton>(window)
            .Where(static radio => radio.IsEffectivelyVisible && radio.IsChecked == true)
            .Select(static radio => UiTree.NameOf(radio) ?? string.Empty)];
    }

    /// <summary>
    /// Finds each visible text of the screen that ends past the right edge of the window. A text in the bars of a chart is
    /// left out, because the bars scroll sideways.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="width">The width of the window.</param>
    /// <returns>The text of each text block past the edge.</returns>
    private static string[] TextPastTheRightEdge(Window window, double width)
    {
        return [.. UiTree.All<TextBlock>(window)
            .Where(block => block.IsEffectivelyVisible
                && block.FindAncestorOfType<ScrollViewer>() is { HorizontalScrollBarVisibility: ScrollBarVisibility.Disabled }
                && block.TranslatePoint(new Point(block.Bounds.Width, 0), window) is { } end
                && end.X > width + 0.5)
            .Select(static block => block.Text ?? string.Empty)];
    }
}
