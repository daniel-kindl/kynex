using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R11 in a headless window: the exercise name in the detail opens the page, and Back returns the focus to it.</summary>
public sealed class ExerciseViewTests : IDisposable
{
    private static readonly decimal[][] s_workouts = [[100m, 100m, 100m], [102.5m, 102.5m], [105m, 100m], [102.5m, 105m], [107.5m, 105m, 100m], [110m, 105m], [107.5m, 107.5m], [112.5m, 107.5m, 105m]];

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task ThePageMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await OpenDetailAsync(width, height, textScale).ConfigureAwait(true);
            UiTree.Capture(window, "Exercise-from-detail-" + Size(width, height, textScale));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Back squat")).ConfigureAwait(true);

            ExerciseViewModel page = Assert.IsType<ExerciseViewModel>(navigator.Current);
            ExerciseChart chart = Assert.Single(UiTree.All<ExerciseChart>(window));
            Assert.Equal("Est. 1RM chart, 5 Dec 2026 to 13 Jan", AutomationProperties.GetName(chart));
            Assert.Equal(8, page.Chart!.Points.Count);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.LabelsNotInName(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Exercise-" + Size(width, height, textScale));

            UiTree.All<ScrollViewer>(window).First().ScrollToEnd();
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Exercise-end-" + Size(width, height, textScale));
        });
    }

    [Fact]
    public Task TheLongestMetricNameFitsTheNarrowPageWithTheLargestText()
    {
        return Ui.RunAsync(async () =>
        {
            Guid workout = await _workspace.FinishedAssistedWorkoutAsync().ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640, 2).ConfigureAwait(true);
            await navigator.ShowDetailAsync(workout).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Assisted pull-up")).ConfigureAwait(true);

            ToggleButton least = UiTree.Find<ToggleButton>(window, UiTree.Text("MetricLeastAssistance"));
            Assert.Equal(TextWrapping.Wrap, Assert.Single(UiTree.All<TextBlock>(least)).TextWrapping);
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Exercise-assisted");
        });
    }

    [Fact]
    public Task ATapOnTheChosenMetricKeepsItChosen()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await OpenDetailAsync(UiTree.WIDE, 914, 1).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Back squat")).ConfigureAwait(true);
            ToggleButton volume = UiTree.Find<ToggleButton>(window, UiTree.Text("MetricVolume"));

            for (int tap = 0; tap < 2; tap++)
            {
                volume.IsChecked = !volume.IsChecked;
                await ((Presentation.AsyncCommand)volume.Command!).ExecuteAsync().ConfigureAwait(true);
                await UiTree.WaitAsync().ConfigureAwait(true);

                Assert.Equal([UiTree.Text("MetricVolume")], UiTree.All<ToggleButton>(window).Where(static button => button.IsChecked == true).Select(UiTree.NameOf), StringComparer.Ordinal);
            }

            UiTree.Capture(window, "Exercise-volume");
        });
    }

    [Fact]
    public Task BackReturnsTheFocusToTheNameOfTheExercise()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await OpenDetailAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Back squat")).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Back"))).ConfigureAwait(true);

            _ = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);
            Button focused = Assert.IsType<Button>(window.FocusManager?.GetFocusedElement());
            Assert.Equal("Back squat", UiTree.NameOf(focused));
        });
    }

    private async Task<(Window Window, Navigator Navigator)> OpenDetailAsync(double width, double height, double textScale)
    {
        Guid last = Guid.Empty;
        foreach (decimal[] weights in s_workouts)
        {
            if (last != Guid.Empty)
            {
                _workspace.Clock.Advance(TimeSpan.FromDays(5.5));
            }

            last = await _workspace.FinishedWorkoutAsync(weights).ConfigureAwait(true);
        }

        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await navigator.ShowDetailAsync(last).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, navigator);
    }

    private static string Size(double width, double height, double textScale)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");
    }
}
