using System;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R11 in a headless window: the name of a cardio activity in the detail opens its page, and Back returns the focus to it.</summary>
public sealed class CardioViewTests : IDisposable
{
    private static readonly (int Seconds, int Metres, int BeatsPerMinute)[] s_runs = [(1711, 4600, 156), (1830, 5000, 154), (1766, 4800, 155), (1903, 5300, 151), (1988, 5600, 150), (1931, 5500, 147)];

    private static readonly string[] s_metrics = ["MetricPace", "MetricDistance", "MetricHeartRate"];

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
            string size = string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");
            (Window window, Navigator navigator) = await OpenDetailAsync(width, height, textScale).ConfigureAwait(true);
            UiTree.Capture(window, "Cardio-from-detail-" + size);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CardioRunning"))).ConfigureAwait(true);

            _ = Assert.IsType<CardioViewModel>(navigator.Current);
            foreach (string metric in s_metrics)
            {
                await UiTree.ClickAsync(UiTree.Find<ToggleButton>(window, UiTree.Text(metric))).ConfigureAwait(true);
                ExerciseChart chart = Assert.Single(UiTree.All<ExerciseChart>(window));
                Assert.Equal(UiTree.Text(metric) + " chart, 5 Dec 2026 to 9 Jan", AutomationProperties.GetName(chart));
                Assert.Equal(6, chart.Data!.Points.Count);
                Assert.Empty(TargetAudit.Run(window));
                Assert.Empty(TargetAudit.LabelsNotInName(window));
                Assert.Empty(TargetAudit.ClippedText(window));
                UiTree.Capture(window, metric + "-" + size);
            }
        });
    }

    [Fact]
    public Task BackReturnsTheFocusToTheNameOfTheActivity()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await OpenDetailAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CardioRunning"))).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Back"))).ConfigureAwait(true);

            _ = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);
            Assert.Equal(UiTree.Text("CardioRunning"), UiTree.NameOf(Assert.IsType<Button>(window.FocusManager?.GetFocusedElement())));
        });
    }

    private async Task<(Window Window, Navigator Navigator)> OpenDetailAsync(double width, double height, double textScale)
    {
        Guid last = Guid.Empty;
        foreach ((int seconds, int metres, int beatsPerMinute) in s_runs)
        {
            if (last != Guid.Empty)
            {
                _workspace.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromSeconds(seconds));
            }

            last = await _workspace.FinishedCardioAsync(CardioType.Running, TimeSpan.FromSeconds(seconds), metres, beatsPerMinute).ConfigureAwait(true);
        }

        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await navigator.ShowDetailAsync(last).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, navigator);
    }
}
