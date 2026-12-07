using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>
/// AC-045 and UPD-F05: an automatic check never starts a download, a download needs an explicit request, and the
/// transfer starts only after a check that confirms a fresh ledger and the same release.
/// </summary>
public sealed class UpdateCenterTests : IDisposable
{
    private readonly UpdateCenterHarness _h = new();

    public void Dispose()
    {
        _h.Dispose();
    }

    [Theory]
    [InlineData(UpdateCheckTrigger.Scheduled)]
    [InlineData(UpdateCheckTrigger.Manual)]
    public async Task ACheckNeverStartsADownloadAsync(UpdateCheckTrigger trigger)
    {
        _h.Publish();

        UpdateStatus status = await _h.Center.CheckAsync(trigger, CancellationToken.None);

        Assert.NotNull(status.Candidate);
        Assert.Empty(_h.Scheduler.Scheduled);
        Assert.Empty(_h.Apks.Requests);
        Assert.Null(_h.Downloads.Record);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Idle, _h.Center.Snapshot.Phase);
    }

    [Fact]
    public async Task StartChecksOnTheScheduleAndShowsTheBannerAsync()
    {
        _h.Publish();
        List<UpdateSnapshot> seen = [];
        _h.Center.Changed += (_, _) => seen.Add(_h.Center.Snapshot);

        await _h.Center.StartAsync(CancellationToken.None);

        Assert.True(_h.Center.Snapshot.IsBannerVisible);
        Assert.Equal("Synthetic notes for 1.2.0.", _h.Center.Snapshot.Candidate!.Notes);
        Assert.NotEmpty(seen);
        Assert.Empty(_h.Scheduler.Scheduled);
        Assert.Empty(_h.Apks.Requests);
    }

    [Fact]
    public async Task ARequestStoresTheConsentAndSchedulesTheTransferOnceAsync()
    {
        _h.Publish();
        UpdateStatus status = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);

        bool scheduled = await _h.Center.RequestDownloadAsync(status.Candidate!, CancellationToken.None);

        Assert.True(scheduled);
        Assert.Equal([_h.Apk.Length], _h.Scheduler.Scheduled);
        Assert.Equal(status.Candidate!.Manifest.Digest, _h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Waiting, _h.Center.Snapshot.Phase);
        Assert.Empty(_h.Apks.Requests);
    }

    [Fact]
    public async Task ARefusedJobClearsTheConsentAsync()
    {
        _h.Publish();
        UpdateStatus status = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);
        _h.Scheduler.Accepts = false;

        Assert.False(await _h.Center.RequestDownloadAsync(status.Candidate!, CancellationToken.None));

        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Failed, _h.Center.Snapshot.Phase);
        Assert.Equal(DownloadFailure.NotScheduled, _h.Center.Snapshot.Failure);
    }

    [Fact]
    public async Task TheTransferWithAFreshCheckOfTheSameReleaseMakesTheApkReadyAsync()
    {
        await RequestAsync();

        DownloadResult? result = await _h.Center.RunTransferAsync(CancellationToken.None);

        Assert.Equal(DownloadOutcome.Ready, result!.Outcome);
        Assert.Equal(_h.Apk, _h.Downloads.Verified);
        Assert.Equal(UpdatePhase.Ready, _h.Center.Snapshot.Phase);
        Assert.True(_h.Center.Snapshot.Download!.IsVerified);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(new DownloadProgress(_h.Apk.Length, _h.Apk.Length), _h.Center.Snapshot.Progress);
    }

    [Fact]
    public async Task WithNoRequestTheTransferDownloadsNothingAsync()
    {
        _h.Publish();
        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);

        DownloadResult? result = await _h.Center.RunTransferAsync(CancellationToken.None);

        Assert.Null(result);
        Assert.Empty(_h.Apks.Requests);
    }

    [Fact]
    public async Task AStaleLedgerRefusesTheDownloadAsync()
    {
        _h.Releases.LiveLedger = _h.Signer.SignedEnvelope(new LedgerFields(1, UpdateCenterHarness.Start.AddDays(-31)));
        await RequestAsync();

        DownloadResult? result = await _h.Center.RunTransferAsync(CancellationToken.None);

        AssertRefused(result, DownloadFailure.RevocationNotFresh);
    }

    [Fact]
    public async Task AFailedCheckRefusesTheDownloadAsync()
    {
        await RequestAsync();
        _h.Releases.ListFailure = RetryCategory.Offline;

        DownloadResult? result = await _h.Center.RunTransferAsync(CancellationToken.None);

        AssertRefused(result, DownloadFailure.CheckFailed);
    }

    [Fact]
    public async Task AnInvalidLedgerRefusesTheDownloadAsync()
    {
        await RequestAsync();
        _h.Releases.LiveLedger = [1, 2, 3];

        DownloadResult? result = await _h.Center.RunTransferAsync(CancellationToken.None);

        AssertRefused(result, DownloadFailure.RevocationNotFresh);
    }

    [Fact]
    public async Task ANewerReleaseInTheCheckAsksAgainAsync()
    {
        await RequestAsync();
        _h.Publish("1.3.0", 13, 4, SyntheticApk.Bytes(1000, seed: 8));

        DownloadResult? result = await _h.Center.RunTransferAsync(CancellationToken.None);

        AssertRefused(result, DownloadFailure.CandidateChanged);
        Assert.Equal(ReleaseVersion.Parse("1.3.0"), _h.Center.Snapshot.Candidate!.Manifest.Version);
        Assert.True(_h.Center.Snapshot.IsBannerVisible);
    }

    [Fact]
    public async Task ARevokedReleaseIsNotDownloadedAsync()
    {
        await RequestAsync();
        _h.Releases.LiveLedger = _h.Signer.SignedEnvelope(new LedgerFields(2, UpdateCenterHarness.Start) { Versions = ["1.2.0"] });

        DownloadResult? result = await _h.Center.RunTransferAsync(CancellationToken.None);

        AssertRefused(result, DownloadFailure.NoCandidate);
    }

    [Fact]
    public async Task WithNoPinnedKeyNothingIsOfferedOrDownloadedAsync()
    {
        using UpdateCenterHarness unconfigured = new(MetadataFixtures.Unpinned);
        unconfigured.Publish();

        UpdateStatus status = await unconfigured.Center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);
        unconfigured.Preferences.Preferences = UpdatePreferences.Default with { ConsentedDigest = new string('a', 64) };
        DownloadResult? result = await unconfigured.Center.RunTransferAsync(CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.NotConfigured, status.Outcome);
        Assert.False(unconfigured.Center.Snapshot.IsBannerVisible);
        Assert.Equal(DownloadFailure.NotConfigured, result!.Failure);
        Assert.Empty(unconfigured.Apks.Requests);
    }

    [Fact]
    public async Task AnInterruptionKeepsTheConsentForTheResumeAsync()
    {
        await RequestAsync();
        using CancellationTokenSource stop = new();
        _h.Apks.ThenBreakAfter(50_000, stop.Cancel);

        DownloadResult? first = await _h.Center.RunTransferAsync(stop.Token);

        Assert.Equal(DownloadOutcome.Interrupted, first!.Outcome);
        Assert.Equal(UpdatePhase.Interrupted, _h.Center.Snapshot.Phase);
        Assert.NotNull(_h.Preferences.Preferences.ConsentedDigest);

        DownloadResult? second = await _h.Restart().RunTransferAsync(CancellationToken.None);

        Assert.Equal(DownloadOutcome.Ready, second!.Outcome);
        Assert.Equal(new ApkRange(50_000, FakeApkSource.ENTITY_TAG), _h.Apks.Requests[^1]);
    }

    [Fact]
    public async Task CancelRemovesThePartialFileTheConsentAndTheJobAsync()
    {
        await RequestAsync();
        using CancellationTokenSource stop = new();
        _h.Apks.ThenBreakAfter(50_000, stop.Cancel);
        _ = await _h.Center.RunTransferAsync(stop.Token);

        await _h.Center.CancelDownloadAsync(CancellationToken.None);

        Assert.Equal(1, _h.Scheduler.Cancels);
        Assert.Null(_h.Downloads.Record);
        Assert.False(_h.Downloads.HasPartial);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Idle, _h.Center.Snapshot.Phase);
        Assert.Contains(("v1.2.0", CleanupReason.Cancelled), _h.Listener.CleanedUp);
    }

    [Fact]
    public async Task APermanentFailureClearsTheConsentAsync()
    {
        await RequestAsync();
        _h.Apks.Content = SyntheticApk.Bytes(_h.Apk.Length, seed: 99);

        DownloadResult? result = await _h.Center.RunTransferAsync(CancellationToken.None);

        Assert.Equal(DownloadFailure.HashMismatch, result!.Failure);
        Assert.Equal(UpdatePhase.Failed, _h.Center.Snapshot.Phase);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
    }

    private async Task RequestAsync()
    {
        _h.Publish();
        UpdateStatus status = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None).ConfigureAwait(false);
        Assert.True(await _h.Center.RequestDownloadAsync(status.Candidate!, CancellationToken.None).ConfigureAwait(false));
    }

    private void AssertRefused(DownloadResult? result, DownloadFailure reason)
    {
        Assert.Equal(new DownloadResult(DownloadOutcome.Failed, reason, 0), result);
        Assert.Empty(_h.Apks.Requests);
        Assert.Equal(UpdatePhase.Failed, _h.Center.Snapshot.Phase);
        Assert.Equal(reason, _h.Center.Snapshot.Failure);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Contains(("v1.2.0", reason), _h.Listener.Refused);
    }
}
