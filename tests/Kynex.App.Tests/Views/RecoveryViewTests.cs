using System;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.HeartRate;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-020, AC-027 and AC-060 in a headless window: the recovery card on Home, the gap on the active workout and the
/// blocked notification line meet the target rules, have names and fit with the largest font.
/// </summary>
public sealed class RecoveryViewTests : IDisposable
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 900, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    [InlineData(800, 360, 1)]
    public Task TheRecoveryCardOffersResumeFinishAndDiscardAndFits(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            await RecordThenEndTheProcessAsync().ConfigureAwait(true);

            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);

            TrainViewModel home = Assert.IsType<TrainViewModel>(navigator.Current);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("RecoveryTitle"));
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("OpenWorkoutTitle")));
            _ = UiTree.Find<TextBlock>(window, home.RecoveryText);
            _ = UiTree.Find<Button>(window, UiTree.Text("ResumeWorkout"));
            _ = UiTree.Find<Button>(window, UiTree.Text("Finish"));
            _ = UiTree.Find<Button>(window, UiTree.Text("Discard"));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Home-Recovery-{width}x{height}-{textScale * 100}"));
        });
    }

    [Fact]
    public Task HomeDuringARecordingShowsNoFinishAndNoDiscard()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            Assert.True(await navigator.GoBackAsync().ConfigureAwait(true));
            UiTree.Settle();

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("OpenWorkoutTitle"));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Finish")));
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Discard")));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheActiveWorkoutShowsTheGapAndTheBlockedNotificationLineAndFits(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            await RecordThenEndTheProcessAsync().ConfigureAwait(true);
            _workspace.Notifications.IsBlocked = true;
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, textScale: textScale).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ResumeWorkout"))).ConfigureAwait(true);

            ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            _ = UiTree.Find<TextBlock>(window, Assert.Single(active.Recording.Gaps));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("NotificationsBlocked"));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Active-Gap-{textScale * 100}"));
        });
    }

    private async Task RecordThenEndTheProcessAsync()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel).ConfigureAwait(true);
        _ = (await _workspace.Services.Sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(true)).Session!.Id;
        await _workspace.Services.Recording.SyncAsync(TestWorkspace.Cancel).ConfigureAwait(true);
        await _workspace.ConnectAsync().ConfigureAwait(true);
        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        _workspace.HeartRateSource.LastAttempt.Notify(0x06, 120);
        await _workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(true);
        _workspace.Clock.Advance(TimeSpan.FromMinutes(10));
        _workspace.Restart();
    }
}
