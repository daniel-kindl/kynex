using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.VisualTree;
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
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenSettings"));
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
            _ = UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"));
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenUpdates"));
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
    [InlineData("install-blocked")]
    [InlineData("install-checking")]
    [InlineData("install-handed-off")]
    [InlineData("install-permission")]
    [InlineData("install-failed")]
    public Task EachStateMeetsTheTargetRulesAt320(string state)
    {
        return ShowStateAsync(state, UiTree.NARROW, 640, textScale: 1);
    }

    [Theory]
    [InlineData("available")]
    [InlineData("downloading")]
    [InlineData("failed")]
    [InlineData("ready")]
    [InlineData("install-blocked")]
    [InlineData("install-permission")]
    public Task TheStatesFitWithTheLargestFont(string state)
    {
        return ShowStateAsync(state, UiTree.NARROW, 640, textScale: 2);
    }

    [Theory]
    [InlineData("available")]
    [InlineData("downloading")]
    [InlineData("ready")]
    [InlineData("install-permission")]
    public async Task TheStatesFitAt411AndInLandscape(string state)
    {
        await ShowStateAsync(state, UiTree.WIDE, 840, textScale: 1);
        await ShowStateAsync(state, 840, UiTree.WIDE, textScale: 1);
    }

    [Theory]
    [InlineData("current", "UpdateCurrent", "IconCheck")]
    [InlineData("check-failed", "UpdateCheckFailed", "IconAlert")]
    [InlineData("not-configured", "UpdateNotConfigured", "IconDownload")]
    public Task TheCheckStatusHasTextAndOneIcon(string state, string text, string icon)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowAsync(Snapshot(state), UiTree.NARROW, 640, textScale: 1).ConfigureAwait(true);

            TextBlock status = UiTree.All<TextBlock>(window).Single(block => string.Equals(block.Text, UiTree.Text(text), StringComparison.Ordinal));
            Visual row = Assert.IsType<Grid>(status.GetVisualParent());
            Path shown = Assert.Single(row.GetVisualChildren().OfType<Path>(), path => path.IsEffectivelyVisible);
            Assert.True(Application.Current!.TryGetResource(icon, theme: null, out object? geometry));
            Assert.Same(geometry, shown.Data);
        });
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

    [Fact]
    public Task TheInstallButtonAsksTheUpdater()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowAsync(Snapshot("ready"), UiTree.NARROW, 640, 1).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("UpdateInstall"))).ConfigureAwait(true);

            Assert.Equal(["Install"], _workspace.Updates!.Calls);
        });
    }

    [Fact]
    public Task TheSettingsButtonOpensTheInstallSetting()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowAsync(Snapshot("install-permission"), UiTree.NARROW, 640, 1).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("UpdateInstallSettings"))).ConfigureAwait(true);

            Assert.Equal(["InstallSettings"], _workspace.Updates!.Calls);
        });
    }

    [Fact]
    public Task DuringAWorkoutTheScreenHasNoInstallButton()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowAsync(Snapshot("install-blocked"), UiTree.NARROW, 640, 1, openWorkout: true).ConfigureAwait(true);

            Assert.False(UiTree.Has<Button>(window, UiTree.Text("UpdateInstall")));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("UpdateInstallBlocked"));
            _ = UiTree.Find<Button>(window, UiTree.Text("UpdateDelete"));
        });
    }

    private Task ShowStateAsync(string state, double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await ShowAsync(Snapshot(state), width, height, textScale, openWorkout: string.Equals(state, "install-blocked", StringComparison.Ordinal)).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UpdateViewModel update = Assert.IsType<UpdateViewModel>(navigator.Current);
            Assert.Equal(!update.IsDownloading, UiTree.Has<Button>(window, UiTree.Text("UpdateCheck")));
            Assert.Equal(update.CanDownload, UiTree.Has<Button>(window, update.DownloadText));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Update-{state}-{width}x{height}-{textScale * 100}"));
        });
    }

    private async Task<(Window Window, Navigator Navigator)> ShowAsync(UpdateSnapshot snapshot, double width, double height, double textScale, bool openWorkout = false)
    {
        _workspace.Updates!.Snapshot = snapshot;
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        if (openWorkout)
        {
            await Assert.IsType<HomeViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(true);
        }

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
            "ready" or "install-blocked" => offered with { Phase = UpdatePhase.Ready, Download = record with { IsVerified = true } },
            "install-checking" => offered with { Phase = UpdatePhase.Ready, Download = record with { IsVerified = true }, Install = InstallPhase.Checking },
            "install-handed-off" => offered with { Phase = UpdatePhase.Ready, Download = record with { IsVerified = true }, Install = InstallPhase.HandedOff },
            "install-permission" => offered with { Phase = UpdatePhase.Ready, Download = record with { IsVerified = true }, InstallFailure = InstallFailure.PermissionNeeded },
            "install-failed" => offered with { InstallFailure = InstallFailure.SignerMismatch },
            "failed" => offered with { Phase = UpdatePhase.Failed, Failure = DownloadFailure.RevocationNotFresh },
            "current" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.Completed, Revocation = RevocationState.Fresh } },
            "check-failed" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.Failed, Failure = RetryCategory.Offline } },
            "not-configured" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.NotConfigured } },
            _ => offered,
        };
    }
}
