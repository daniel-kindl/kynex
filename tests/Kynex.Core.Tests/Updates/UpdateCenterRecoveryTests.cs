using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>
/// AC-046 and plan D6: the app start finds a download that a process end left with no callback. It resumes it, waits for
/// the job that Android keeps, or removes it after a stop by the user.
/// </summary>
public sealed class UpdateCenterRecoveryTests : IDisposable
{
    private readonly UpdateCenterHarness _h = new();

    public void Dispose()
    {
        _h.Dispose();
    }

    [Fact]
    public async Task AStartWithNoJobSchedulesTheResumeAsync()
    {
        await InterruptAsync();

        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);

        Assert.Equal(2, _h.Scheduler.Scheduled.Count);
        Assert.Equal(UpdatePhase.Waiting, center.Snapshot.Phase);
        Assert.NotNull(_h.Downloads.Record);
        Assert.Equal(("v1.2.0", TransferRecovery.Rescheduled), Assert.Single(_h.Listener.Recovered));
    }

    [Fact]
    public async Task AStartWithAPendingJobWaitsForItAsync()
    {
        await InterruptAsync();
        _h.Scheduler.IsPending = true;

        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);

        _ = Assert.Single(_h.Scheduler.Scheduled);
        Assert.Equal(UpdatePhase.Waiting, center.Snapshot.Phase);
        Assert.Equal(("v1.2.0", TransferRecovery.JobPending), Assert.Single(_h.Listener.Recovered));
    }

    [Fact]
    public async Task AStartAfterAStopByTheUserKeepsTheDownloadForATapAsync()
    {
        await InterruptAsync();
        _h.Scheduler.StoppedByUser = true;

        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);

        _ = Assert.Single(_h.Scheduler.Scheduled);
        Assert.NotNull(_h.Downloads.Record);
        Assert.True(_h.Downloads.HasPartial);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Interrupted, center.Snapshot.Phase);
        Assert.Empty(_h.Listener.CleanedUp);
        Assert.Equal(("v1.2.0", TransferRecovery.StoppedByUser), Assert.Single(_h.Listener.Recovered));
    }

    [Fact]
    public async Task ALaterStartAfterAUserExitStillWaitsForATapAsync()
    {
        await InterruptAsync();
        _h.Scheduler.StoppedByUser = true;
        await _h.Restart().StartAsync(CancellationToken.None);
        _h.Scheduler.StoppedByUser = false;

        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);

        _ = Assert.Single(_h.Scheduler.Scheduled);
        Assert.True(_h.Downloads.HasPartial);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Idle, center.Snapshot.Phase);
    }

    [Fact]
    public async Task ARevocationAfterTheStartRemovesTheDownloadAndItsConsentAsync()
    {
        await InterruptAsync();
        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);
        Assert.Equal(UpdatePhase.Waiting, center.Snapshot.Phase);
        _h.Releases.LiveLedger = _h.Signer.SignedEnvelope(new LedgerFields(2, UpdateCenterHarness.Start) { Versions = ["1.2.0"] });

        _ = await center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);

        Assert.Null(_h.Downloads.Record);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Idle, center.Snapshot.Phase);
        Assert.Equal(DownloadFailure.None, center.Snapshot.Failure);
        Assert.Equal(1, _h.Scheduler.Cancels);
        Assert.Contains(("v1.2.0", CleanupReason.Revoked), _h.Listener.CleanedUp);
    }

    [Fact]
    public async Task ANewerReleaseAfterTheStartRemovesTheDownloadAndItsConsentAsync()
    {
        await InterruptAsync();
        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);
        Assert.Equal(UpdatePhase.Waiting, center.Snapshot.Phase);
        _h.Publish("1.3.0", 13, 4);

        _ = await center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);

        Assert.Null(_h.Downloads.Record);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Idle, center.Snapshot.Phase);
        Assert.Equal(1, _h.Scheduler.Cancels);
        Assert.Contains(("v1.2.0", CleanupReason.Obsolete), _h.Listener.CleanedUp);
    }

    [Fact]
    public async Task ANewTapForAnExpiredPartialKeepsItsConsentAndItsJobAsync()
    {
        await InterruptAsync();
        _h.Time.Advance(UpdateDownloader.PartialTimeToLive + TimeSpan.FromDays(1));
        Assert.True(await _h.Center.RequestDownloadAsync(_h.Center.Snapshot.Candidate!, CancellationToken.None));
        using CancellationTokenSource stop = new();
        _h.Apks.ThenBreakAfter(60_000, stop.Cancel);

        DownloadResult? result = await _h.Center.RunTransferAsync(stop.Token);

        Assert.Equal(DownloadOutcome.Interrupted, result!.Outcome);
        Assert.Contains(("v1.2.0", CleanupReason.Expired), _h.Listener.CleanedUp);
        Assert.Equal("v1.2.0", _h.Preferences.Preferences.ConsentedTag);
        Assert.Equal(0, _h.Scheduler.Cancels);
        Assert.Equal(60_000, _h.Downloads.Record!.PartialBytes);
    }

    [Fact]
    public async Task TheJobCheckKeepsTheConsentOfANewerRequestAsync()
    {
        await InterruptAsync();
        _h.Releases.LiveLedger = _h.Signer.SignedEnvelope(new LedgerFields(2, UpdateCenterHarness.Start.AddDays(-40)));
        _h.Publish("1.3.0", 13, 4);
        UpdateStatus stale = await _h.Center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);
        Assert.Equal("v1.3.0", stale.Candidate!.Manifest.Tag);
        Assert.NotNull(_h.Downloads.Record);
        Assert.True(await _h.Center.RequestDownloadAsync(stale.Candidate, CancellationToken.None));
        _h.Releases.LiveLedger = _h.Signer.SignedEnvelope(new LedgerFields(3, UpdateCenterHarness.Start));
        using CancellationTokenSource stop = new();
        _h.Apks.ThenBreakAfter(60_000, stop.Cancel);

        DownloadResult? result = await _h.Center.RunTransferAsync(stop.Token);

        Assert.Equal(DownloadOutcome.Interrupted, result!.Outcome);
        Assert.Contains(("v1.2.0", CleanupReason.Obsolete), _h.Listener.CleanedUp);
        Assert.Equal("v1.3.0", _h.Preferences.Preferences.ConsentedTag);
    }

    [Fact]
    public async Task AStartWithAPendingJobAfterAUserExitWaitsForTheJobAsync()
    {
        await InterruptAsync();
        _h.Scheduler.StoppedByUser = true;
        _h.Scheduler.IsPending = true;

        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);

        Assert.Equal(0, _h.Scheduler.Cancels);
        Assert.NotNull(_h.Downloads.Record);
        Assert.Equal(UpdatePhase.Waiting, center.Snapshot.Phase);
        Assert.Equal(("v1.2.0", TransferRecovery.JobPending), Assert.Single(_h.Listener.Recovered));
    }

    [Fact]
    public async Task AnExpiredPartialDownloadNeedsANewTapAsync()
    {
        await InterruptAsync();
        _h.Time.Advance(UpdateDownloader.PartialTimeToLive + TimeSpan.FromDays(1));

        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);

        _ = Assert.Single(_h.Scheduler.Scheduled);
        Assert.Null(_h.Downloads.Record);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Idle, center.Snapshot.Phase);
        Assert.Contains(("v1.2.0", CleanupReason.Expired), _h.Listener.CleanedUp);
        Assert.Empty(_h.Listener.Recovered);
    }

    [Fact]
    public async Task AnInstalledReleaseClearsTheDownloadQuietlyAsync()
    {
        await InterruptAsync();
        _h.Installed = ReleaseFixtures.Installed("1.2.0", 12);

        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);

        _ = Assert.Single(_h.Scheduler.Scheduled);
        Assert.Null(_h.Downloads.Record);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Idle, center.Snapshot.Phase);
        Assert.Equal(DownloadFailure.None, center.Snapshot.Failure);
        Assert.Empty(_h.Listener.Recovered);
    }

    [Fact]
    public async Task AStartWithAVerifiedApkAndALeftConsentSchedulesNothingAsync()
    {
        _h.Publish();
        UpdateStatus status = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);
        _ = await _h.Center.RequestDownloadAsync(status.Candidate!, CancellationToken.None);
        Assert.Equal(DownloadOutcome.Ready, (await _h.Center.RunTransferAsync(CancellationToken.None))!.Outcome);
        _h.Preferences.Preferences = _h.Preferences.Preferences with { ConsentedDigest = status.Candidate!.Manifest.Digest, ConsentedTag = "v1.2.0" };

        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);

        _ = Assert.Single(_h.Scheduler.Scheduled);
        Assert.Equal(UpdatePhase.Ready, center.Snapshot.Phase);
        Assert.Empty(_h.Listener.Recovered);
    }

    [Fact]
    public async Task AStartWhenAndroidRefusesTheJobShowsTheInterruptionAsync()
    {
        await InterruptAsync();
        _h.Scheduler.Accepts = false;

        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);

        Assert.Equal(UpdatePhase.Interrupted, center.Snapshot.Phase);
        Assert.NotNull(_h.Preferences.Preferences.ConsentedDigest);
        Assert.NotNull(_h.Downloads.Record);
        Assert.Equal(("v1.2.0", TransferRecovery.NotRescheduled), Assert.Single(_h.Listener.Recovered));
    }

    [Fact]
    public async Task AStartWithNoConsentRecoversNothingAsync()
    {
        _h.Publish();

        await _h.Center.StartAsync(CancellationToken.None);

        Assert.Empty(_h.Scheduler.Scheduled);
        Assert.Empty(_h.Listener.Recovered);
        Assert.Equal(UpdatePhase.Idle, _h.Center.Snapshot.Phase);
    }

    [Fact]
    public async Task TurningOnTheNotificationAsksForTheAccessAsync()
    {
        await _h.Center.SetNotificationsAsync(enabled: false, CancellationToken.None);
        Assert.Equal(0, _h.Notifier.AccessRequests);

        await _h.Center.SetNotificationsAsync(enabled: true, CancellationToken.None);

        Assert.Equal(1, _h.Notifier.AccessRequests);
    }

    private async Task InterruptAsync()
    {
        _h.Publish();
        UpdateStatus status = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None).ConfigureAwait(false);
        Assert.True(await _h.Center.RequestDownloadAsync(status.Candidate!, CancellationToken.None).ConfigureAwait(false));
        using CancellationTokenSource stop = new();
        _h.Apks.ThenBreakAfter(50_000, stop.Cancel);
        Assert.Equal(DownloadOutcome.Interrupted, (await _h.Center.RunTransferAsync(stop.Token).ConfigureAwait(false))!.Outcome);
    }
}
