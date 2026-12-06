using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>AC-045: the banner can be dismissed for a version, and the optional notification posts once per version.</summary>
public sealed class UpdateCenterBannerTests : IDisposable
{
    private readonly UpdateCenterHarness _h = new();

    public void Dispose()
    {
        _h.Dispose();
    }

    [Fact]
    public async Task DismissHidesTheBannerForThatVersionAlsoAfterARestartAsync()
    {
        _h.Publish();
        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);

        await _h.Center.DismissBannerAsync(CancellationToken.None);

        Assert.False(_h.Center.Snapshot.IsBannerVisible);
        Assert.NotNull(_h.Center.Snapshot.Candidate);
        UpdateCenter restarted = _h.Restart();
        await restarted.StartAsync(CancellationToken.None);
        Assert.False(restarted.Snapshot.IsBannerVisible);
        Assert.Empty(_h.Scheduler.Scheduled);
    }

    [Fact]
    public async Task ANewerVersionShowsTheBannerAgainAsync()
    {
        _h.Publish();
        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);
        await _h.Center.DismissBannerAsync(CancellationToken.None);
        _h.Publish("1.3.0", 13, 4, SyntheticApk.Bytes(1000, seed: 8));

        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);

        Assert.True(_h.Center.Snapshot.IsBannerVisible);
    }

    [Fact]
    public async Task TheNotificationIsOffByDefaultAsync()
    {
        _h.Publish();

        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);

        Assert.Empty(_h.Notifier.Shown);
    }

    [Fact]
    public async Task WhenTurnedOnTheNotificationPostsOncePerVersionAsync()
    {
        _h.Publish();
        await _h.Center.SetNotificationsAsync(enabled: true, CancellationToken.None);

        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);
        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);
        _h.Publish("1.3.0", 13, 4, SyntheticApk.Bytes(1000, seed: 8));
        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);

        Assert.Equal(["v1.2.0", "v1.3.0"], _h.Notifier.Shown);
        Assert.True(_h.Center.Snapshot.Preferences.NotificationsEnabled);
    }

    [Fact]
    public async Task ADismissedVersionPostsNoNotificationAsync()
    {
        _h.Publish();
        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);
        await _h.Center.DismissBannerAsync(CancellationToken.None);
        await _h.Center.SetNotificationsAsync(enabled: true, CancellationToken.None);

        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);

        Assert.Empty(_h.Notifier.Shown);
    }

    [Fact]
    public async Task APreferenceStoreFailureLeavesTheDefaultsAsync()
    {
        _h.Publish();
        _h.Preferences.FailLoad = true;

        await _h.Center.StartAsync(CancellationToken.None);

        Assert.Equal(UpdatePreferences.Default, _h.Center.Snapshot.Preferences);
        Assert.True(_h.Center.Snapshot.IsBannerVisible);
    }

    [Fact]
    public async Task StartRemovesOrphanFilesAndShowsAReadyApkAsync()
    {
        _h.Downloads.OrphanFile = true;

        await _h.Center.StartAsync(CancellationToken.None);

        Assert.False(_h.Downloads.OrphanFile);
        Assert.Contains((null, CleanupReason.Orphan), _h.Listener.CleanedUp);
        Assert.Null(_h.Center.Snapshot.Download);
    }

    [Fact]
    public async Task AReadyApkShowsAfterARestartAsync()
    {
        _h.Publish();
        UpdateStatus status = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);
        _ = await _h.Center.RequestDownloadAsync(status.Candidate!, CancellationToken.None);
        _ = await _h.Center.RunTransferAsync(CancellationToken.None);

        UpdateCenter restarted = _h.Restart();
        await restarted.StartAsync(CancellationToken.None);

        Assert.Equal(UpdatePhase.Ready, restarted.Snapshot.Phase);
        Assert.True(restarted.Snapshot.Download!.IsVerified);
    }

    [Fact]
    public async Task ARevocationAfterTheDownloadRemovesThePendingApkAsync()
    {
        _h.Publish();
        UpdateStatus status = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);
        _ = await _h.Center.RequestDownloadAsync(status.Candidate!, CancellationToken.None);
        _ = await _h.Center.RunTransferAsync(CancellationToken.None);
        _h.Releases.LiveLedger = _h.Signer.SignedEnvelope(new LedgerFields(2, UpdateCenterHarness.Start) { Versions = ["1.2.0"] });

        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);

        Assert.Null(_h.Downloads.Verified);
        Assert.Null(_h.Center.Snapshot.Download);
        Assert.Equal(UpdatePhase.Idle, _h.Center.Snapshot.Phase);
        Assert.Contains(("v1.2.0", CleanupReason.Revoked), _h.Listener.CleanedUp);
    }
}
