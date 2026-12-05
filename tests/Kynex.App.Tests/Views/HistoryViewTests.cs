using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-024, AC-027 and AC-060 in a headless window: History by date and the complete detail meet the target rules, have
/// names and headings, and fit at the narrowest width, in landscape and with the largest font.
/// </summary>
public sealed class HistoryViewTests : IDisposable
{
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");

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
    public Task HistoryByDateAndTheDetailMeetTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            Guid later = await RecordWorkoutsAsync().ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            string size = string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");

            TextBlock heading = UiTree.Find<TextBlock>(window, new DateOnly(2026, 12, 5).ToString("D", s_english));
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(heading));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "History-" + size);

            Button row = UiTree.All<Button>(window).Single(button => button.DataContext is HistoryItem item && item.SessionId == later);
            await UiTree.ClickAsync(row).ConfigureAwait(true);

            _ = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);
            _ = UiTree.Find<TextBlock>(window, "Felt strong");
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("NotesTitle"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("DetailPeakHeartRate"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Detail-" + size);
        });
    }

    [Fact]
    public Task AWorkoutAcrossMidnightShowsTheNextDayInItsRow()
    {
        return Ui.RunAsync(async () =>
        {
            _workspace.Clock.Advance(TimeSpan.FromMinutes(330));
            _ = await FinishedAsync(TimeSpan.FromMinutes(70)).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, "23:30 to 00:40 (next day)");
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "History-midnight");
        });
    }

    /// <summary>
    /// An early workout and a later workout on 5 December, the later one with notes, a squat and a run, and a
    /// workout on 6 December.
    /// </summary>
    private async Task<Guid> RecordWorkoutsAsync()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
        _workspace.Clock.Advance(TimeSpan.FromHours(3));
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid later = await _workspace.FinishedWorkoutAsync(sets: 3).ConfigureAwait(true);
        Guid run = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.Corrections.AddCardioActivityAsync(later, run, CardioType.Running, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        Assert.True(Distance.TryFromMetres(5000, out Distance? distance));
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(150, out HeartRateBpm? average));
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(172, out HeartRateBpm? peak));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.Corrections.RecordCardioAsync(later, run, distance, resistance: null, average, peak, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.Corrections.ReplaceNotesAsync(later, "Felt strong", TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        _ = await _workspace.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
        return later;
    }

    private async Task<Guid> FinishedAsync(TimeSpan duration)
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(true)).Session!.Id;
        _workspace.Clock.Advance(duration);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        return sessionId;
    }
}
