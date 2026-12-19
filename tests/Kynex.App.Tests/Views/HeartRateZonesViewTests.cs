using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// HR-001, R4 and R15 in a headless window: the zone settings, the heart rate of the detail and the warm-up toggle
/// meet the target rules, have names and headings, and fit at the narrowest width, in landscape and with the largest font.
/// </summary>
public sealed class HeartRateZonesViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task TheZoneSettingsMeetTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowZonesAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            HeartRateZonesViewModel zones = Assert.IsType<HeartRateZonesViewModel>(navigator.Current);
            zones.MaximumText = "190";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("SaveZones"))).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Equal(1, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("ZonesTitle"))));
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("ZoneLimitsTitle"))));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("ZonesEstimate"));
            _ = UiTree.Find<TextBlock>(window, "171 to 190 bpm");
            // Owner decision 2026-12-19: the top of zone 5 is always the maximum, so it has no field. Age, maximum and five starts.
            Assert.Equal(7, UiTree.All<TextBox>(window).Count(static box => !string.IsNullOrEmpty(AutomationProperties.GetName(box))));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Zones-" + Size(width, height, textScale));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task TheHeartRateOfTheDetailMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            await _workspace.SaveMaximumAsync(200).ConfigureAwait(true);
            Guid sessionId = await _workspace.FinishedWithReadingsAsync().ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowDetailAsync(sessionId).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("DetailCoverage"));
            _ = UiTree.Find<TextBlock>(window, "161 bpm");
            Assert.Equal(3, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("ZoneTimesTitle"))));
            _ = UiTree.Find<Button>(window, UiTree.Text("RecalculateZones"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Detail-heart-rate-" + Size(width, height, textScale));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task AWorkoutWithASensorButNoValidReadingShowsUnavailableInTheDetail(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            Guid sessionId = await _workspace.FinishedWithSensorOnlyAsync().ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, textScale: textScale).ConfigureAwait(true);
            await navigator.ShowDetailAsync(sessionId).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("HeartRateNoCoverage"));
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("DetailCoverage")));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Detail-heart-rate-unavailable-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task AWorkoutThatNeverHadASensorHasNoHeartRateSectionInTheDetailAndTheSummary()
    {
        return Ui.RunAsync(async () =>
        {
            Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);

            await navigator.ShowDetailAsync(sessionId).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            AssertNoHeartRate(window);

            await navigator.ShowSummaryAsync(sessionId).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            AssertNoHeartRate(window);
        });
    }

    private static void AssertNoHeartRate(Window window)
    {
        Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("HeartRateLabel")));
        Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("HeartRateNoCoverage")));
        Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("ZonesNoneAtStart")));
        Assert.False(UiTree.Has<Button>(window, UiTree.Text("RecalculateZones")));
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task TheWarmUpToggleHasANameAndMeetsTheTargetRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            ToggleButton toggle = Assert.Single(UiTree.All<ToggleButton>(window), static button => button.IsVisible && string.Equals(AutomationProperties.GetName(button), UiTree.Text("WarmUpSet"), StringComparison.Ordinal));
            toggle.IsChecked = true;
            UiTree.Settle();

            Assert.True(active.IsWarmup);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-warm-up-" + Size(width, height, textScale));
        });
    }

    private static string Size(double width, double height, double textScale)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");
    }
}
