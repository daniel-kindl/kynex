using System;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// The heart rate visuals in a headless window: the zone bar and the trend of a cardio activity, the heart rate and the
/// zone strip and the rest strip of a strength workout, and the chart of the detail. Each meets the target rules and fits with the
/// largest font, and each chart has a name for a screen reader (R15, invariant 5).
/// </summary>
public sealed class HeartRateVisualsViewTests : IDisposable
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Polar H10 A1B2C3");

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
    public Task TheCardioHeartRateShowsItsZoneAndTheTrend(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await StartAsync(width, height, textScale).ConfigureAwait(true);
            await active.AddCardioAsync(CardioType.IndoorCycling).ConfigureAwait(true);
            await active.StartCardioCommand.ExecuteAsync().ConfigureAwait(true);
            await _workspace.ConnectAsync().ConfigureAwait(true);
            await DriveAsync(active, from: 128, to: 152, seconds: 120).ConfigureAwait(true);
            Stale(active, seconds: 20);
            await DriveAsync(active, from: 150, to: 146, seconds: 60).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Equal((true, true, true), (active.HeartRate.IsLive, active.Live.HasZones, active.Live.HasZone));
            _ = UiTree.Find<TextBlock>(window, active.Live.ZoneText);
            Assert.Equal(active.Live.ZoneBarName, Avalonia.Automation.AutomationProperties.GetName(Assert.Single(UiTree.All<ZoneBar>(window))));
            Assert.False(string.IsNullOrEmpty(Avalonia.Automation.AutomationProperties.GetName(Assert.Single(UiTree.All<HeartRateChart>(window)))));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Cardio-zones-" + Size(width, height, textScale));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task TheRestStripShowsNoHeartRateChangeAndTheZoneStripShowsTheZone(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await StartAsync(width, height, textScale).ConfigureAwait(true);
            await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await _workspace.ConnectAsync().ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            await DriveAsync(active, from: 120, to: 158, seconds: 40).ConfigureAwait(true);
            await active.CompleteSetCommand.ExecuteAsync().ConfigureAwait(true);
            await DriveAsync(active, from: 156, to: 122, seconds: 30).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Equal((true, true, true, true), (active.HasRest, active.RestProgress > 0, active.HeartRate.IsLive, active.Live.HasRecovery));
            Assert.False(UiTree.Has<TextBlock>(window, active.Live.RecoveryText));
            _ = UiTree.Find<TextBlock>(window, active.Live.ZoneText);
            Assert.Equal(active.Live.ZoneBarName, Avalonia.Automation.AutomationProperties.GetName(Assert.Single(UiTree.All<ZoneBar>(window))));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Strength-rest-" + Size(width, height, textScale));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task TheDetailChartShowsTheHeartRateOnTheZonesWithItsGap(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            await _workspace.SaveMaximumAsync(190).ConfigureAwait(true);
            Guid sessionId = await _workspace.FinishedIntervalWorkoutAsync().ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowDetailAsync(sessionId).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);

            HeartRateChart chart = Assert.Single(UiTree.All<HeartRateChart>(window));
            Assert.Equal(detail.HeartRate.ChartName, Avalonia.Automation.AutomationProperties.GetName(chart));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("HeartRateChartGaps"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            ScrollTo(chart);
            await UiTree.WaitAsync().ConfigureAwait(true);
            UiTree.Capture(window, "Detail-chart-" + Size(width, height, textScale));
        });
    }

    private async Task<(Window Window, ActiveWorkoutViewModel Active)> StartAsync(double width, double height, double textScale)
    {
        await _workspace.SaveMaximumAsync(190).ConfigureAwait(true);
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel).ConfigureAwait(true);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
        return (window, Assert.IsType<ActiveWorkoutViewModel>(navigator.Current));
    }

    /// <summary>Sends a reading every 2 s that moves from one value to another, and lets the screen tick after each.</summary>
    /// <param name="active">The workout screen.</param>
    /// <param name="from">The first value.</param>
    /// <param name="to">The value at the end.</param>
    /// <param name="seconds">The time of the readings.</param>
    /// <returns>A task that completes after the last reading.</returns>
    private async Task DriveAsync(ActiveWorkoutViewModel active, int from, int to, int seconds)
    {
        for (int second = 0; second < seconds; second += 2)
        {
            int bpm = from + ((to - from) * second / seconds) + ((second / 2 % 3) - 1);
            _workspace.HeartRateSource.LastAttempt.Notify(0x06, (byte)bpm);
            await _workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(true);
            active.Tick();
            _workspace.Clock.Advance(TimeSpan.FromSeconds(2));
        }
    }

    /// <summary>Sends no reading, so the value goes stale and the trend breaks.</summary>
    /// <param name="active">The workout screen.</param>
    /// <param name="seconds">The time without a reading.</param>
    private void Stale(ActiveWorkoutViewModel active, int seconds)
    {
        for (int second = 0; second < seconds; second += 2)
        {
            _workspace.Clock.Advance(TimeSpan.FromSeconds(2));
            active.Tick();
        }
    }

    private static void ScrollTo(Control control)
    {
        ScrollViewer scroller = control.FindAncestorOfType<ScrollViewer>()!;
        Point? top = control.TranslatePoint(default, (Control)scroller.Content!);
        scroller.Offset = new Vector(0, Math.Max(0, top!.Value.Y - 160));
    }

    private static string Size(double width, double height, double textScale)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");
    }
}
