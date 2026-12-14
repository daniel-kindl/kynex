using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Text;
using Kynex.Core.Updates;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-045 and AC-046: the banner can be dismissed and leaves the workouts usable, the update screen shows the notes and
/// each download state, and only a tap asks for a download.
/// </summary>
public sealed class UpdateScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new(updates: true);
    private readonly UpdateCandidate _candidate = FakeUpdateCenter.Candidate();

    private FakeUpdateCenter Updates => _workspace.Updates!;

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task WithNoUpdaterHomeShowsNoBannerAndNoUpdateEntry()
    {
        using TestWorkspace plain = new();
        Navigator navigator = new();
        await navigator.StartAsync(plain.Context(navigator));
        HomeViewModel home = Assert.IsType<HomeViewModel>(navigator.Current);

        Assert.False(home.HasUpdates);
        Assert.False(home.IsUpdateBannerVisible);
    }

    [Fact]
    public async Task HomeShowsTheBannerAndKeepsTheWorkoutActions()
    {
        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate);

        HomeViewModel home = await StartHomeAsync();

        Assert.True(home.HasUpdates);
        Assert.True(home.IsUpdateBannerVisible);
        Assert.Equal("[" + TextKey.UPDATE_AVAILABLE + "]", home.UpdateBannerText);
        Assert.True(home.StartFreeCommand.CanExecute(parameter: null));
        Assert.Empty(Updates.Calls);
    }

    [Fact]
    public async Task DismissHidesTheBanner()
    {
        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate);
        HomeViewModel home = await StartHomeAsync();

        await home.DismissUpdateCommand.ExecuteAsync();

        Assert.False(home.IsUpdateBannerVisible);
        Assert.Equal(["Dismiss"], Updates.Calls);
    }

    [Fact]
    public async Task AfterDismissAFreeWorkoutStarts()
    {
        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate);
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));
        HomeViewModel home = Assert.IsType<HomeViewModel>(navigator.Current);
        await home.DismissUpdateCommand.ExecuteAsync();

        await home.StartFreeCommand.ExecuteAsync();

        _ = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        Assert.False(home.IsUpdateBannerVisible);
        Assert.Equal(["Dismiss"], Updates.Calls);
    }

    [Fact]
    public async Task TheBannerFollowsTheUpdaterOnEachTick()
    {
        HomeViewModel home = await StartHomeAsync();
        Assert.False(home.IsUpdateBannerVisible);

        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate);
        home.Tick();

        Assert.True(home.IsUpdateBannerVisible);
    }

    [Fact]
    public async Task TheBannerOpensTheUpdateScreenAndBackReturnsHome()
    {
        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate);
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));

        await Assert.IsType<HomeViewModel>(navigator.Current).OpenUpdatesCommand.ExecuteAsync();

        UpdateViewModel update = Assert.IsType<UpdateViewModel>(navigator.Current);
        Assert.Equal("Synthetic notes.", update.NotesText);
        Assert.True(await navigator.GoBackAsync());
        _ = Assert.IsType<HomeViewModel>(navigator.Current);
        Assert.Empty(Updates.Calls);
    }

    [Fact]
    public async Task OnlyTheDownloadTapAsksForTheDownload()
    {
        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate);
        UpdateViewModel update = await ShowUpdateAsync();
        Assert.True(update.CanDownload);
        Assert.Empty(Updates.Calls);

        await update.DownloadCommand.ExecuteAsync();

        Assert.Equal(["Download"], Updates.Calls);
        Assert.Same(_candidate, Updates.Requested);
        Assert.True(update.IsWaiting);
        Assert.False(update.CanDownload);
        Assert.True(update.CanCancel);
    }

    [Fact]
    public async Task TheScreenShowsTheVersionTheNotesAndTheSize()
    {
        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate);

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.True(update.HasCandidate);
        Assert.Equal("[" + TextKey.UPDATE_AVAILABLE + "]", update.StatusText);
        Assert.Equal("Synthetic notes.", update.NotesText);
        Assert.Equal("[" + TextKey.UPDATE_DOWNLOAD + "]", update.DownloadText);
        Assert.Equal("12.3", UpdateViewModel.Megabytes(12_345_678, System.Globalization.CultureInfo.GetCultureInfo("en-US")));
    }

    [Fact]
    public async Task EmptyNotesShowTheNoNotesText()
    {
        Updates.Snapshot = FakeUpdateCenter.Offered(FakeUpdateCenter.Candidate(notes: string.Empty));

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.Equal("[" + TextKey.UPDATE_NO_NOTES + "]", update.NotesText);
    }

    [Fact]
    public async Task AWithdrawnVersionIsWarnedAlsoWhenANewerVersionIsOffered()
    {
        UpdateSnapshot offered = FakeUpdateCenter.Offered(_candidate);
        Updates.Snapshot = offered with { Status = offered.Status! with { InstalledRevoked = true } };

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.Equal("Withdrawn, download " + _candidate.Manifest.Version, update.StatusText);
        Assert.True(update.IsStatusAttention);
        Assert.True(update.HasCandidate);
        Assert.True(update.CanDownload);
    }

    [Theory]
    [InlineData("none", TextKey.UPDATE_NOT_CHECKED, "neutral")]
    [InlineData("checking", TextKey.UPDATE_CHECKING, "neutral")]
    [InlineData("current", TextKey.UPDATE_CURRENT, "good")]
    [InlineData("not-due", TextKey.UPDATE_CURRENT, "good")]
    [InlineData("not-due-after-failure", TextKey.UPDATE_CHECK_FAILED, "attention")]
    [InlineData("rate-limited", TextKey.UPDATE_CHECK_LIMITED, "attention")]
    [InlineData("rate-limited-online", TextKey.UPDATE_CHECK_LIMITED, "attention")]
    [InlineData("revoked-current", TextKey.UPDATE_INSTALLED_REVOKED, "attention")]
    [InlineData("revoked-not-due", TextKey.UPDATE_INSTALLED_REVOKED, "attention")]
    [InlineData("failed", TextKey.UPDATE_CHECK_FAILED, "attention")]
    [InlineData("store-failed", TextKey.UPDATE_CHECK_FAILED, "attention")]
    [InlineData("store-failed-rate-limited", TextKey.UPDATE_CHECK_FAILED, "attention")]
    [InlineData("not-configured", TextKey.UPDATE_NOT_CONFIGURED, "neutral")]
    public async Task TheStatusTellsTheResultOfTheCheck(string state, string key, string kind)
    {
        Updates.Snapshot = state switch
        {
            "checking" => new UpdateSnapshot { IsChecking = true },
            "current" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.Completed, Revocation = RevocationState.Fresh } },
            "not-due" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.NotDue, IsCached = true } },
            "not-due-after-failure" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.NotDue, IsCached = true, LastCheckFailed = true } },
            "rate-limited" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.RateLimited, Failure = RetryCategory.RateLimited, IsCached = true, LastCheckFailed = true } },
            "rate-limited-online" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.Failed, Failure = RetryCategory.RateLimited, IsCached = true, LastCheckFailed = true } },
            "revoked-current" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.Completed, Revocation = RevocationState.Fresh, InstalledRevoked = true } },
            "revoked-not-due" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.NotDue, IsCached = true, InstalledRevoked = true } },
            "failed" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.Failed, Failure = RetryCategory.Offline, LastCheckFailed = true } },
            "store-failed-rate-limited" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.StoreFailed, Failure = RetryCategory.RateLimited } },
            "store-failed" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.StoreFailed } },
            "not-configured" => new UpdateSnapshot { Status = new UpdateStatus { Outcome = UpdateCheckOutcome.NotConfigured } },
            _ => UpdateSnapshot.Initial,
        };

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.Equal("[" + key + "]", update.StatusText);
        Assert.Equal(string.Equals(kind, "good", StringComparison.Ordinal), update.IsStatusGood);
        Assert.Equal(string.Equals(kind, "attention", StringComparison.Ordinal), update.IsStatusAttention);
        Assert.Equal(string.Equals(kind, "neutral", StringComparison.Ordinal), update.IsStatusNeutral);
        Assert.False(update.HasCandidate);
        Assert.False(update.CanDownload);
        Assert.Equal(!string.Equals(state, "checking", StringComparison.Ordinal), update.CheckCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task TheProgressIsMeasured()
    {
        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate) with { Phase = UpdatePhase.Downloading, Progress = new DownloadProgress(3_086_420, 12_345_678) };

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.True(update.IsDownloading);
        Assert.Equal(25, update.ProgressValue, precision: 0);
        Assert.Equal("[" + TextKey.UPDATE_PROGRESS + "]", update.ProgressText);
        Assert.True(update.CanCancel);
        Assert.False(update.CanDownload);
        Assert.False(update.CheckCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task CancelAsksTheUpdaterToRemoveTheDownload()
    {
        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate) with { Phase = UpdatePhase.Interrupted };
        UpdateViewModel update = await ShowUpdateAsync();
        Assert.True(update.IsInterrupted);
        Assert.True(update.CanDownload);

        await update.CancelCommand.ExecuteAsync();

        Assert.Equal(["Cancel"], Updates.Calls);
        Assert.False(update.CanCancel);
        Assert.True(update.CanDownload);
    }

    [Fact]
    public async Task AReadyApkSaysThatTheInstallIsNotAvailableYet()
    {
        DownloadRecord record = DownloadRecord.Start(_candidate.Manifest, TestWorkspace.T0) with { IsVerified = true, PartialBytes = 0 };
        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate) with { Phase = UpdatePhase.Ready, Download = record };

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.True(update.IsReady);
        Assert.False(update.CanDownload);
        Assert.True(update.CanDelete);
        Assert.False(update.CanCancel);
    }

    [Theory]
    [InlineData(DownloadFailure.LowStorage, TextKey.UPDATE_FAILED_STORAGE)]
    [InlineData(DownloadFailure.Offline, TextKey.UPDATE_FAILED_NETWORK)]
    [InlineData(DownloadFailure.ServerError, TextKey.UPDATE_FAILED_NETWORK)]
    [InlineData(DownloadFailure.RateLimited, TextKey.UPDATE_FAILED_RATE)]
    [InlineData(DownloadFailure.ClientError, TextKey.UPDATE_FAILED_SOURCE)]
    [InlineData(DownloadFailure.InvalidResponse, TextKey.UPDATE_FAILED_SOURCE)]
    [InlineData(DownloadFailure.SizeMismatch, TextKey.UPDATE_FAILED_MISMATCH)]
    [InlineData(DownloadFailure.HashMismatch, TextKey.UPDATE_FAILED_MISMATCH)]
    [InlineData(DownloadFailure.StorageFailed, TextKey.UPDATE_FAILED_SAVE)]
    [InlineData(DownloadFailure.NotConfigured, TextKey.UPDATE_NOT_CONFIGURED)]
    [InlineData(DownloadFailure.NoCandidate, TextKey.UPDATE_FAILED_GONE)]
    [InlineData(DownloadFailure.RevocationNotFresh, TextKey.UPDATE_FAILED_UNCONFIRMED)]
    [InlineData(DownloadFailure.CheckFailed, TextKey.UPDATE_FAILED_UNCONFIRMED)]
    [InlineData(DownloadFailure.CandidateChanged, TextKey.UPDATE_FAILED_CHANGED)]
    [InlineData(DownloadFailure.NotScheduled, TextKey.UPDATE_FAILED_NOT_STARTED)]
    public async Task AFailureTellsWhatToDo(DownloadFailure failure, string key)
    {
        Updates.Snapshot = FakeUpdateCenter.Offered(_candidate) with { Phase = UpdatePhase.Failed, Failure = failure };

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.True(update.HasFailure);
        Assert.Equal("[" + key + "]", update.FailureText);
        Assert.True(update.CanDownload);
    }

    [Fact]
    public async Task TheNotificationChoiceGoesToTheUpdater()
    {
        UpdateViewModel update = await ShowUpdateAsync();
        Assert.True(update.NotificationsOff);

        await update.NotificationsOnCommand.ExecuteAsync();

        Assert.True(update.NotificationsOn);
        await update.NotificationsOffCommand.ExecuteAsync();
        Assert.Equal(["Notifications:True", "Notifications:False"], Updates.Calls);
    }

    [Fact]
    public async Task CheckRunsAManualCheck()
    {
        UpdateViewModel update = await ShowUpdateAsync();

        await update.CheckCommand.ExecuteAsync();

        Assert.Equal(["Check:Manual"], Updates.Calls);
    }

    [Fact]
    public async Task AReadyApkOffersInstallAndOnlyTheTapAsksTheUpdater()
    {
        Updates.Snapshot = Ready();

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.True(update.CanInstall);
        Assert.True(update.ShowsInstall);
        Assert.True(update.InstallCommand.CanExecute(parameter: null));
        Assert.False(update.IsInstallBlocked);
        Assert.Empty(Updates.Calls);

        await update.InstallCommand.ExecuteAsync();

        Assert.Equal(["Install"], Updates.Calls);
        Assert.True(update.IsHandedOff);
        Assert.False(update.CanInstall);
    }

    [Fact]
    public async Task DuringAnOpenWorkoutInstallIsNotAvailableAndTheDownloadStays()
    {
        Updates.Snapshot = Ready();
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));
        await Assert.IsType<HomeViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync();
        await navigator.ShowUpdatesAsync();
        UpdateViewModel update = Assert.IsType<UpdateViewModel>(navigator.Current);

        Assert.True(update.IsReady);
        Assert.True(update.IsInstallBlocked);
        Assert.False(update.CanInstall);
        Assert.False(update.InstallCommand.CanExecute(parameter: null));
        Assert.True(update.CanDelete);
    }

    [Fact]
    public async Task TheChecksBeforeTheInstallationShow()
    {
        Updates.Snapshot = Ready() with { Install = InstallPhase.Checking };

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.True(update.IsInstallChecking);
        Assert.False(update.CanInstall);
        Assert.False(update.CanDelete);
        Assert.False(update.CheckCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task ADeniedInstallPermissionShowsTheGuidanceAndOpensTheSettings()
    {
        Updates.Snapshot = Ready() with { InstallFailure = InstallFailure.PermissionNeeded };

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.True(update.NeedsInstallPermission);
        Assert.False(update.HasInstallFailure);
        Assert.True(update.CanInstall);
        Assert.False(update.ShowsInstall);

        await update.InstallSettingsCommand.ExecuteAsync();

        Assert.Equal(["InstallSettings"], Updates.Calls);
    }

    [Theory]
    [InlineData(InstallFailure.WorkoutOpen, TextKey.UPDATE_INSTALL_BLOCKED)]
    [InlineData(InstallFailure.Cancelled, TextKey.UPDATE_INSTALL_CANCELLED)]
    [InlineData(InstallFailure.InstallerFailed, TextKey.UPDATE_INSTALL_FAILED)]
    [InlineData(InstallFailure.LowStorage, TextKey.UPDATE_INSTALL_STORAGE)]
    [InlineData(InstallFailure.RevocationNotFresh, TextKey.UPDATE_FAILED_UNCONFIRMED)]
    [InlineData(InstallFailure.CheckFailed, TextKey.UPDATE_FAILED_UNCONFIRMED)]
    [InlineData(InstallFailure.NotConfigured, TextKey.UPDATE_NOT_CONFIGURED)]
    [InlineData(InstallFailure.NoCandidate, TextKey.UPDATE_FAILED_GONE)]
    [InlineData(InstallFailure.CandidateChanged, TextKey.UPDATE_FAILED_CHANGED)]
    [InlineData(InstallFailure.FileChanged, TextKey.UPDATE_INSTALL_REJECTED)]
    [InlineData(InstallFailure.ApkUnreadable, TextKey.UPDATE_INSTALL_REJECTED)]
    [InlineData(InstallFailure.PackageMismatch, TextKey.UPDATE_INSTALL_REJECTED)]
    [InlineData(InstallFailure.VersionMismatch, TextKey.UPDATE_INSTALL_REJECTED)]
    [InlineData(InstallFailure.SignerMismatch, TextKey.UPDATE_INSTALL_REJECTED)]
    [InlineData(InstallFailure.StorageFailed, TextKey.UPDATE_INSTALL_UNAVAILABLE)]
    [InlineData(InstallFailure.NotReady, TextKey.UPDATE_INSTALL_UNAVAILABLE)]
    public async Task AnInstallFailureTellsWhatToDo(InstallFailure failure, string key)
    {
        Updates.Snapshot = Ready() with { InstallFailure = failure };

        UpdateViewModel update = await ShowUpdateAsync();

        Assert.True(update.HasInstallFailure);
        Assert.Equal("[" + key + "]", update.InstallFailureText);
    }

    [Fact]
    public async Task AFailedInstallTapShowsItsReason()
    {
        Updates.Snapshot = Ready();
        Updates.InstallResult = InstallFailure.Cancelled;
        UpdateViewModel update = await ShowUpdateAsync();

        await update.InstallCommand.ExecuteAsync();

        Assert.Equal("[" + TextKey.UPDATE_INSTALL_CANCELLED + "]", update.InstallFailureText);
        Assert.True(update.CanInstall);
    }

    private UpdateSnapshot Ready()
    {
        DownloadRecord record = DownloadRecord.Start(_candidate.Manifest, TestWorkspace.T0) with { IsVerified = true };
        return FakeUpdateCenter.Offered(_candidate) with { Phase = UpdatePhase.Ready, Download = record };
    }

    private async Task<HomeViewModel> StartHomeAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        return Assert.IsType<HomeViewModel>(navigator.Current);
    }

    private async Task<UpdateViewModel> ShowUpdateAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await navigator.ShowUpdatesAsync().ConfigureAwait(false);
        return Assert.IsType<UpdateViewModel>(navigator.Current);
    }
}
