using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-025 and AC-064 in a headless window: Progress has headings, named choices, charts with a unit, a cue for a missing
/// value and a text summary. It meets the target rules and fits at the narrowest width, in landscape and with the
/// largest font.
/// </summary>
public sealed class ProgressViewTests : IDisposable
{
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
    public Task ProgressMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            await RecordWorkoutsAsync().ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            string size = string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");

            _ = Assert.Single(UiTree.All<TextBlock>(window), static block => string.Equals(block.Text, UiTree.Text("ProgressTitle"), StringComparison.Ordinal) && AutomationProperties.GetHeadingLevel(block) == 1);
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("StrengthTitle"))));
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, UiTree.Text("CardioTitle"))));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("ChartVolumeKilograms"));
            _ = UiTree.Find<RadioButton>(window, "Back squat");
            _ = UiTree.Find<RadioButton>(window, UiTree.Text("PeriodTwelveWeeks"));
            Assert.Contains(UiTree.All<Control>(window), static control => (AutomationProperties.GetName(control) ?? string.Empty).StartsWith(UiTree.Text("ChartVolumeKilograms") + ": 2 workouts.", StringComparison.Ordinal));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Progress-" + size);

            ProgressViewModel progress = Assert.IsType<ProgressViewModel>(navigator.Current);
            await progress.CardioSeries[1].SelectCommand.ExecuteAsync().ConfigureAwait(true);
            progress.StrengthChart.ShowsTable = true;
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("ChartDistanceKilometres"));
            Assert.Contains(UiTree.All<TextBlock>(window), static block => block.IsEffectivelyVisible && string.Equals(block.Text, UiTree.Text("ChartNoValue"), StringComparison.Ordinal));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Progress-cardio-table-" + size);
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task AnEmptyPeriodShowsTheEmptyStateAndTheZoneSettings(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, textScale: textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("ProgressEmpty"));
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("StrengthTitle")));
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("EditZones"))).ConfigureAwait(true);
            _ = Assert.IsType<HeartRateZonesViewModel>(navigator.Current);
            Assert.Empty(TargetAudit.Run(window));
        });
    }

    [Fact]
    public Task TheTableToggleHasANameAndReplacesTheBars()
    {
        return Ui.RunAsync(async () =>
        {
            await RecordWorkoutsAsync().ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            ToggleButton toggle = UiTree.All<ToggleButton>(window).First(static button => button.IsEffectivelyVisible && string.Equals(AutomationProperties.GetName(button), UiTree.Text("ShowTable"), StringComparison.Ordinal));

            toggle.IsChecked = true;
            UiTree.Settle();

            Assert.True(Assert.IsType<ProgressViewModel>(navigator.Current).StrengthChart.ShowsTable);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    /// <summary>Two squat workouts, a run with a distance and a run without one, and a workout with heart rate zones.</summary>
    private async Task RecordWorkoutsAsync()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        _ = await _workspace.FinishedWorkoutAsync(sets: 3).ConfigureAwait(true);
        await RunAsync(5000).ConfigureAwait(true);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        await RunAsync(metres: null).ConfigureAwait(true);
        await _workspace.SaveMaximumAsync(200).ConfigureAwait(true);
        _ = await _workspace.FinishedWithReadingsAsync().ConfigureAwait(true);
    }

    private async Task RunAsync(int? metres)
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(true)).Session!.Id;
        _workspace.Clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        await _workspace.WhenSettledAsync().ConfigureAwait(true);
        Guid run = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.Corrections.AddCardioActivityAsync(sessionId, run, CardioType.Running, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        Distance? distance = null;
        if (metres is { } value)
        {
            Assert.True(Distance.TryFromMetres(value, out distance));
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.Corrections.RecordCardioAsync(sessionId, run, distance, resistance: null, averageHeartRate: null, peakHeartRate: null, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
    }
}
