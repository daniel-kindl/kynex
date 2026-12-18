using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>R20 and R22: the check, the download on request, the verification and the handoff to the installer.</summary>
public sealed class UpdaterTests : IDisposable
{
    private readonly UpdaterHarness _harness = new();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _harness.Dispose();
    }

    [Fact]
    public async Task ACheckThatFindsANewerReleaseOffersIt()
    {
        _harness.Feed.Latest = UpdateFixtures.Release("v0.3.0");

        await _harness.Updater.CheckAsync(Cancel);

        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
        Assert.Equal("0.3.0", _harness.Updater.Status.Offer!.Version.ToString());
        Assert.Equal(UpdateProblem.None, _harness.Updater.Status.Problem);
        Assert.True(_harness.Updater.Status.HasOffer);
        Assert.Equal(0, _harness.Downloader.Calls);
    }

    [Fact]
    public async Task ACheckWithNothingNewerSaysUpToDate()
    {
        _harness.Feed.Latest = UpdateFixtures.Release("v0.2.0");

        await _harness.Updater.CheckAsync(Cancel);

        Assert.Equal(UpdatePhase.UpToDate, _harness.Updater.Status.Phase);
        Assert.Null(_harness.Updater.Status.Offer);
    }

    [Fact]
    public async Task ACheckWithNoReleaseAtAllSaysUpToDate()
    {
        _harness.Feed.Latest = null;

        await _harness.Updater.CheckAsync(Cancel);

        Assert.Equal(UpdatePhase.UpToDate, _harness.Updater.Status.Phase);
    }

    [Fact]
    public async Task AFailedCheckThatTheUserStartedSaysSo()
    {
        _harness.Feed.Fails = true;

        await _harness.Updater.CheckAsync(Cancel);

        Assert.Equal(UpdatePhase.Idle, _harness.Updater.Status.Phase);
        Assert.Equal(UpdateProblem.CheckFailed, _harness.Updater.Status.Problem);
    }

    [Fact]
    public async Task AFailedLaunchCheckShowsNothing()
    {
        _harness.Feed.Fails = true;

        await _harness.Updater.CheckAtLaunchAsync(Cancel);

        Assert.Equal(UpdatePhase.Idle, _harness.Updater.Status.Phase);
        Assert.Equal(UpdateProblem.None, _harness.Updater.Status.Problem);
    }

    [Fact]
    public async Task TheLaunchCheckRunsOncePerProcess()
    {
        _harness.Feed.Latest = UpdateFixtures.Release("v0.3.0");

        await _harness.Updater.CheckAtLaunchAsync(Cancel);
        await _harness.Updater.CheckAtLaunchAsync(Cancel);

        Assert.Equal(1, _harness.Feed.Calls);
        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
    }

    [Fact]
    public async Task UpdateDownloadsVerifiesAndHandsTheApkToTheInstaller()
    {
        await _harness.OfferAsync("v0.3.0");

        await _harness.Updater.UpdateAsync(Cancel);

        Assert.Equal(1, _harness.Downloader.Calls);
        Assert.Equal(_harness.Device.ApkPath, _harness.Device.Installed);
        Assert.Equal(UpdatePhase.Installing, _harness.Updater.Status.Phase);
        Assert.Equal(UpdateProblem.None, _harness.Updater.Status.Problem);
    }

    [Fact]
    public async Task AnOpenWorkoutBlocksTheUpdateBeforeTheDownload()
    {
        await _harness.OfferAsync("v0.3.0");
        _harness.Workouts.Open = true;

        await _harness.Updater.UpdateAsync(Cancel);

        Assert.Equal(0, _harness.Downloader.Calls);
        Assert.Null(_harness.Device.Installed);
        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
        Assert.Equal(UpdateProblem.WorkoutOpen, _harness.Updater.Status.Problem);
    }

    [Fact]
    public async Task WithoutTheInstallPermissionKynexOpensTheSettingBeforeTheDownload()
    {
        await _harness.OfferAsync("v0.3.0");
        _harness.Device.CanRequestInstalls = false;

        await _harness.Updater.UpdateAsync(Cancel);

        Assert.Equal(1, _harness.Device.SettingsOpened);
        Assert.Equal(0, _harness.Downloader.Calls);
        Assert.Equal(UpdateProblem.NeedsPermission, _harness.Updater.Status.Problem);
        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
    }

    [Theory]
    [InlineData(DownloadOutcome.Failed, UpdateProblem.DownloadFailed)]
    [InlineData(DownloadOutcome.Mismatch, UpdateProblem.FileMismatch)]
    public async Task AFailedDownloadDeletesTheFileAndSaysWhy(DownloadOutcome outcome, UpdateProblem problem)
    {
        await _harness.OfferAsync("v0.3.0");
        _harness.Downloader.Outcome = outcome;

        await _harness.Updater.UpdateAsync(Cancel);

        Assert.Equal(problem, _harness.Updater.Status.Problem);
        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
        Assert.False(File.Exists(_harness.Device.ApkPath));
        Assert.Null(_harness.Device.Installed);
    }

    [Fact]
    public async Task AnApkWithAnotherSignerIsDeletedAndNotInstalled()
    {
        await _harness.OfferAsync("v0.3.0");
        _harness.Device.Facts = UpdateFixtures.Facts() with { Signers = [new string('c', 64)] };

        await _harness.Updater.UpdateAsync(Cancel);

        Assert.Equal(UpdateProblem.WrongSigner, _harness.Updater.Status.Problem);
        Assert.False(File.Exists(_harness.Device.ApkPath));
        Assert.Null(_harness.Device.Installed);
    }

    [Fact]
    public async Task AWorkoutThatOpensDuringTheDownloadBlocksTheHandoff()
    {
        await _harness.OfferAsync("v0.3.0");
        _harness.Downloader.During = () => _harness.Workouts.Open = true;

        await _harness.Updater.UpdateAsync(Cancel);

        Assert.Equal(UpdateProblem.WorkoutOpen, _harness.Updater.Status.Problem);
        Assert.Null(_harness.Device.Installed);
        Assert.False(File.Exists(_harness.Device.ApkPath));
    }

    [Fact]
    public async Task CancelStopsTheDownloadAndDeletesThePart()
    {
        await _harness.OfferAsync("v0.3.0");
        _harness.Downloader.WaitsForCancel = true;

        Task update = _harness.Updater.UpdateAsync(Cancel);
        await _harness.Downloader.Started.Task.WaitAsync(Cancel);
        Assert.Equal(UpdatePhase.Downloading, _harness.Updater.Status.Phase);
        _harness.Updater.CancelDownload();
        await update.ConfigureAwait(true);

        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
        Assert.Equal(UpdateProblem.None, _harness.Updater.Status.Problem);
        Assert.False(File.Exists(_harness.Device.ApkPath));
        Assert.Null(_harness.Device.Installed);
    }

    [Fact]
    public async Task TheStatusShowsTheDownloadProgress()
    {
        await _harness.OfferAsync("v0.3.0");
        _harness.Downloader.WaitsForCancel = true;
        _harness.Downloader.Progress = 0.25;

        Task update = _harness.Updater.UpdateAsync(Cancel);
        await _harness.Downloader.Started.Task.WaitAsync(Cancel);

        Assert.Equal(0.25, _harness.Updater.Status.Progress);
        _harness.Updater.CancelDownload();
        await update.ConfigureAwait(true);
    }

    [Fact]
    public async Task AFailedHandoffSaysSo()
    {
        await _harness.OfferAsync("v0.3.0");
        _harness.Device.InstallStarts = false;

        await _harness.Updater.UpdateAsync(Cancel);

        Assert.Equal(UpdateProblem.InstallFailed, _harness.Updater.Status.Problem);
        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
    }

    [Fact]
    public async Task TheInstallerAsksOnlyWhileNoWorkoutIsOpen()
    {
        await _harness.OfferAsync("v0.3.0");
        await _harness.Updater.UpdateAsync(Cancel);

        Assert.True(await _harness.Updater.MayConfirmInstallAsync(_harness.Device.LastSession, Cancel));

        _harness.Workouts.Open = true;
        Assert.False(await _harness.Updater.MayConfirmInstallAsync(_harness.Device.LastSession, Cancel));
        Assert.Equal(UpdateProblem.WorkoutOpen, _harness.Updater.Status.Problem);
        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
    }

    [Theory]
    [InlineData(true, UpdateProblem.InstallCancelled)]
    [InlineData(false, UpdateProblem.InstallFailed)]
    public async Task AnInstallerThatEndsWithoutTheUpdateOffersItAgain(bool cancelled, UpdateProblem problem)
    {
        await _harness.OfferAsync("v0.3.0");
        await _harness.Updater.UpdateAsync(Cancel);

        _harness.Updater.OnInstallerFinished(_harness.Device.LastSession, cancelled);

        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
        Assert.Equal(problem, _harness.Updater.Status.Problem);
    }

    /// <summary>Review finding: Cancel shows until the handoff, so it must stop the verification too.</summary>
    [Fact]
    public async Task CancelDuringTheVerificationStopsTheHandoff()
    {
        await _harness.OfferAsync("v0.3.0");
        _harness.Device.HoldInspect = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Task update = _harness.Updater.UpdateAsync(Cancel);
        await _harness.Device.InspectStarted.Task.WaitAsync(Cancel);
        Assert.Equal(UpdatePhase.Downloading, _harness.Updater.Status.Phase);
        _harness.Updater.CancelDownload();
        _harness.Device.HoldInspect.SetResult();
        await update.ConfigureAwait(true);

        Assert.Null(_harness.Device.Installed);
        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
        Assert.Equal(UpdateProblem.None, _harness.Updater.Status.Problem);
        Assert.False(File.Exists(_harness.Device.ApkPath));
    }

    [Fact]
    public async Task TheResultOfAnotherSessionChangesNothing()
    {
        await _harness.OfferAsync("v0.3.0");
        await _harness.Updater.UpdateAsync(Cancel);

        _harness.Updater.OnInstallerFinished(_harness.Device.LastSession + 1, cancelled: true);

        Assert.Equal(UpdatePhase.Installing, _harness.Updater.Status.Phase);
        Assert.False(await _harness.Updater.MayConfirmInstallAsync(_harness.Device.LastSession + 1, Cancel));
        Assert.Equal(UpdatePhase.Installing, _harness.Updater.Status.Phase);
    }

    [Fact]
    public async Task ASessionThatTheWorkoutGuardAbandonedKeepsItsReason()
    {
        await _harness.OfferAsync("v0.3.0");
        await _harness.Updater.UpdateAsync(Cancel);
        int session = _harness.Device.LastSession;
        _harness.Workouts.Open = true;

        Assert.False(await _harness.Updater.MayConfirmInstallAsync(session, Cancel));
        _harness.Updater.OnInstallerFinished(session, cancelled: true);

        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
        Assert.Equal(UpdateProblem.WorkoutOpen, _harness.Updater.Status.Problem);
    }

    [Fact]
    public async Task AnInstallerResultBeforeTheHandoffReturnsKeepsItsReason()
    {
        await _harness.OfferAsync("v0.3.0");
        _harness.Device.OnCommitted = session => _harness.Updater.OnInstallerFinished(session, cancelled: true);

        await _harness.Updater.UpdateAsync(Cancel);

        Assert.Equal(UpdatePhase.Available, _harness.Updater.Status.Phase);
        Assert.Equal(UpdateProblem.InstallCancelled, _harness.Updater.Status.Problem);
    }

    [Fact]
    public async Task UpdateWithoutAnOfferDoesNothing()
    {
        await _harness.Updater.UpdateAsync(Cancel);

        Assert.Equal(0, _harness.Downloader.Calls);
        Assert.Equal(UpdatePhase.Idle, _harness.Updater.Status.Phase);
    }

    [Fact]
    public async Task AnUnreadableInstalledAppFailsTheCheck()
    {
        _harness.Device.App = null;
        _harness.Feed.Latest = UpdateFixtures.Release("v0.3.0");

        await _harness.Updater.CheckAsync(Cancel);

        Assert.Equal(UpdateProblem.CheckFailed, _harness.Updater.Status.Problem);
        Assert.Equal(0, _harness.Feed.Calls);
    }

    [Fact]
    public async Task EachChangeRaisesTheEvent()
    {
        int changes = 0;
        _harness.Updater.Changed += (_, _) => changes++;
        _harness.Feed.Latest = UpdateFixtures.Release("v0.3.0");

        await _harness.Updater.CheckAsync(Cancel);

        Assert.True(changes >= 2);
    }
}
