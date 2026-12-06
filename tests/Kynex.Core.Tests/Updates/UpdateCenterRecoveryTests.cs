using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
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
    public async Task AStartAfterAStopByTheUserRemovesTheDownloadAsync()
    {
        await InterruptAsync();
        _h.Scheduler.StoppedByUser = true;

        UpdateCenter center = _h.Restart();
        await center.StartAsync(CancellationToken.None);

        _ = Assert.Single(_h.Scheduler.Scheduled);
        Assert.Null(_h.Downloads.Record);
        Assert.False(_h.Downloads.HasPartial);
        Assert.Null(_h.Preferences.Preferences.ConsentedDigest);
        Assert.Equal(UpdatePhase.Idle, center.Snapshot.Phase);
        Assert.Contains(("v1.2.0", CleanupReason.Cancelled), _h.Listener.CleanedUp);
        Assert.Equal(("v1.2.0", TransferRecovery.StoppedByUser), Assert.Single(_h.Listener.Recovered));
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
