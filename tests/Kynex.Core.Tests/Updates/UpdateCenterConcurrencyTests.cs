using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>
/// A check, an app start and the preference changes during a transfer: none waits for the transfer, and no change of the
/// preferences is lost.
/// </summary>
public sealed class UpdateCenterConcurrencyTests : IDisposable
{
    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(5);
    private readonly UpdateCenterHarness _h = new();
    private readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Dispose()
    {
        _ = _release.TrySetResult();
        _h.Dispose();
    }

    [Fact]
    public async Task ACheckDuringATransferDoesNotWaitForItAsync()
    {
        await RequestAsync();
        Task<DownloadResult?> transfer = await StartHeldTransferAsync(_h.Center);

        Task<UpdateStatus> check = _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);

        Assert.Same(check, await Task.WhenAny(check, Task.Delay(s_limit, TimeProvider.System, TestContext.Current.CancellationToken)));
        Assert.False(_h.Center.Snapshot.IsChecking);
        Assert.Equal(UpdatePhase.Downloading, _h.Center.Snapshot.Phase);
        _release.SetResult();
        Assert.Equal(DownloadOutcome.Ready, (await transfer.ConfigureAwait(true))!.Outcome);
        Assert.Equal(UpdatePhase.Ready, _h.Center.Snapshot.Phase);
    }

    [Fact]
    public async Task AStartDuringATransferKeepsTheConsentThatTheTransferClearedAsync()
    {
        await RequestAsync();
        UpdateCenter job = _h.Restart();
        Task<DownloadResult?> transfer = await StartHeldTransferAsync(job);
        _h.Preferences.HoldNextLoad();

        Task start = job.StartAsync(CancellationToken.None);
        _release.SetResult();
        Assert.Equal(DownloadOutcome.Ready, (await transfer.ConfigureAwait(true))!.Outcome);
        _h.Preferences.ReleaseLoad();
        await start.ConfigureAwait(true);
        await job.SetNotificationsAsync(enabled: true, CancellationToken.None).ConfigureAwait(true);

        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.True(_h.Preferences.Preferences.NotificationsEnabled);
        Assert.Equal(UpdatePhase.Ready, job.Snapshot.Phase);
    }

    [Fact]
    public async Task AStartDuringATransferDoesNotScheduleTheRunningJobAgainAsync()
    {
        await RequestAsync();
        UpdateCenter job = _h.Restart();
        Task<DownloadResult?> transfer = await StartHeldTransferAsync(job);

        await job.StartAsync(CancellationToken.None).ConfigureAwait(true);

        _ = Assert.Single(_h.Scheduler.Scheduled);
        Assert.Empty(_h.Listener.Recovered);
        _release.SetResult();
        Assert.Equal(DownloadOutcome.Ready, (await transfer.ConfigureAwait(true))!.Outcome);
    }

    [Fact]
    public async Task TwoPreferenceChangesAtTheSameTimeKeepBothAsync()
    {
        _h.Publish();
        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None);
        _h.Preferences.HoldNextSave();

        Task notifications = _h.Center.SetNotificationsAsync(enabled: true, CancellationToken.None);
        Task dismiss = _h.Center.DismissBannerAsync(CancellationToken.None);
        _h.Preferences.ReleaseSave();
        await Task.WhenAll(notifications, dismiss);

        Assert.True(_h.Preferences.Preferences.NotificationsEnabled);
        Assert.Equal("1.2.0", _h.Preferences.Preferences.DismissedVersion);
    }

    private async Task RequestAsync()
    {
        _h.Publish();
        UpdateStatus status = await _h.Center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None).ConfigureAwait(false);
        Assert.True(await _h.Center.RequestDownloadAsync(status.Candidate!, CancellationToken.None).ConfigureAwait(false));
    }

    private async Task<Task<DownloadResult?>> StartHeldTransferAsync(UpdateCenter center)
    {
        _h.Apks.ThenHoldAfter(50_000, _held, _release.Task);
        Task<DownloadResult?> transfer = Task.Run(() => center.RunTransferAsync(CancellationToken.None), TestContext.Current.CancellationToken);
        Assert.Same(_held.Task, await Task.WhenAny(_held.Task, Task.Delay(s_limit, TimeProvider.System, TestContext.Current.CancellationToken)).ConfigureAwait(false));
        return transfer;
    }
}
