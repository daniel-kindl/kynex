using System;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Updates;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-045, AC-027 and AC-060 in a headless window: the update banner and each state of the update screen meet the
/// target rules, have names, and fit at 320 dp, at 411 dp, in landscape and with the largest font.
/// </summary>
public sealed class UpdateViewTests : IDisposable
{
    private const string LONG_NOTES = "Synthetic notes. Kynex keeps the rest timer when the screen turns off.\n"
        + "- The history shows the average heart rate.\n- The sensor screen finds a strap faster.\n"
        + "Each line is plain text. A link such as https://example.com/notes stays text.";

    private readonly TestWorkspace _workspace = new(updates: true);
    private readonly UpdateCandidate _candidate = FakeUpdateCenter.Candidate(notes: LONG_NOTES);

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 840, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task TheBannerLeavesTheWorkoutActionsFirstAndMeetsTheTargetRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _workspace.Updates!.Snapshot = FakeUpdateCenter.Offered(_candidate);

            (Window window, _) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            _ = UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"));
            _ = UiTree.Find<Button>(window, UiTree.Text("UpdateBannerOpen"));
            _ = UiTree.Find<Button>(window, UiTree.Text("UpdateBannerDismiss"));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenUpdates"));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Home-UpdateBanner-{width}-{textScale * 100}"));
        });
    }

    [Fact]
    public Task DismissHidesTheBannerAndKeepsTheUpdateEntry()
    {
        return Ui.RunAsync(async () =>
        {
            _workspace.Updates!.Snapshot = FakeUpdateCenter.Offered(_candidate);
            (Window window, _) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("UpdateBannerDismiss"))).ConfigureAwait(true);

            Assert.False(UiTree.Has<Button>(window, UiTree.Text("UpdateBannerOpen")));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenUpdates"));
            _ = UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"));
        });
    }

    [Theory]
    [InlineData("available")]
    [InlineData("waiting")]
    [InlineData("downloading")]
    [InlineData("interrupted")]
    [InlineData("ready")]
    [InlineData("failed")]
    [InlineData("current")]
    [InlineData("check-failed")]
    [InlineData("not-configured")]
    public Task EachStateMeetsTheTargetRulesAt320(string state)
    {
        return ShowStateAsync(state, UiTree.NARROW, 640, textScale: 1);
    }

    [Theory]
    [InlineData("available")]
    [InlineData("downloading")]
    [InlineData("failed")]
    public Task TheStatesFitWithTheLargestFont(string state)
    {
        return ShowStateAsync(state, UiTree.NARROW, 640, textScale: 2);
    }

    [Theory]
    [InlineData("available")]
    [InlineData("downloading")]
    public async Task TheStatesFitAt411AndInLandscape(string state)
    {
        await ShowStateAsync(state, UiTree.WIDE, 840, textScale: 1);
        await ShowStateAsync(state, 840, UiTree.WIDE, textScale: 1);
    }

    [Fact]
    public Task TheDownloadButtonAsksTheUpdater()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await ShowAsync(FakeUpdateCenter.Offered(_candidate), UiTree.NARROW, 640, 1).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, ((UpdateViewModel)navigator.Current).DownloadText)).ConfigureAwait(true);

            Assert.Equal(["Download"], _workspace.Updates!.Calls);
            _ = UiTree.Find<Button>(window, UiTree.Text("UpdateCancel"));
        });
    }

    private Task ShowStateAsync(string state, double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await ShowAsync(Snapshot(state), width, height, textScale).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UpdateViewModel update = Assert.IsType<UpdateViewModel>(navigator.Current);
            _ = UiTree.Find<Button>(window, UiTree.Text("UpdateCheck"));
            Assert.Equal(update.CanDownload, UiTree.Has<Button>(window, update.DownloadText));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Update-{state}-{width}x{height}-{textScale * 100}"));
        });
    }

    private async Task<(Window Window, Navigator Navigator)> ShowAsync(UpdateSnapshot snapshot, double width, double height, double textScale)
    {
        _workspace.Updates!.Snapshot = snapshot;
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await navigator.ShowUpdatesAsync().ConfigureAwait(true);
        UiTree.Settle();
        return (window, navigator);
    }

    private UpdateSnapshot Snapshot(string state)
    {
        UpdateSnapshot offered = FakeUpdateCenter.Offered(_candidate);
        DownloadRecord record = DownloadRecord.Start(_candidate.Manifest, TestWorkspace.T0);
        return state switch
        {
            "waiting" => offered with { Phase = UpdatePhase.Waiting },
            "downloading" => offered with { Phase = UpdatePhase.Downloading, Progress = new DownloadProgress(4_100_000, _candidate.Manifest.ApkSize) },
            "interrupted" => offered with { Phase = UpdatePhase.Interrupted, Download = record with { PartialBytes = 4_100_000 } },
            "ready" => offered with { Phase = UpdatePhase.Ready, Download = record with { IsVerified = true } },
            "failed" => offered with { Phase = UpdatePhase.Failed, Failure = DownloadFailure.RevocationNotFresh },
            "current" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.Completed, Revocation = RevocationState.Fresh } },
            "check-failed" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.Failed, Failure = RetryCategory.Offline } },
            "not-configured" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.NotConfigured } },
            _ => offered,
        };
    }
}
