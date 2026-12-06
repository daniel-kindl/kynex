using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Xunit;
using static Kynex.Core.Tests.HealthSync.HealthSyncFixture;

namespace Kynex.Core.Tests.HealthSync;

/// <summary>
/// Invariant 7: a request for a sync returns at once and never throws. A fault goes to the listener. Requests during a run
/// start one more run. A failed attempt starts a timer for its next attempt time.
/// </summary>
public sealed class HealthSyncBackgroundTests : IDisposable
{
    private readonly HealthSyncFixture _fixture = new();
    private readonly FakeHealthPlatform _platform;
    private readonly HealthConnectSync _sync;

    public HealthSyncBackgroundTests()
    {
        _platform = _fixture.Platform;
        _sync = _fixture.Sync;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _fixture.Dispose();
    }

    [Fact]
    public async Task ARequestReturnsAtOnceWhileHealthConnectWaits()
    {
        _ = _fixture.Add(Workout(1));
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _platform.Gate = gate;

        _sync.RequestSync();
        Task idle = _sync.WhenIdleAsync();

        Assert.False(idle.IsCompleted);
        _platform.Gate = null;
        gate.SetResult();
        await idle.WaitAsync(Cancel);
        Assert.Equal(HealthExportState.UpToDate, _sync.Status.Export);
    }

    [Fact]
    public async Task RequestsDuringARunStartOneMoreRun()
    {
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _platform.Gate = gate;
        _sync.RequestSync();
        while (_platform.AccessChecks == 0)
        {
            await Task.Delay(1, Cancel);
        }

        _sync.RequestSync();
        _sync.RetryNow();
        _sync.RequestSync();
        _platform.Gate = null;
        gate.SetResult();
        await _sync.WhenIdleAsync().WaitAsync(Cancel);

        Assert.Equal(2, _platform.AccessChecks);
        Assert.Equal(2, _fixture.Listener.Events.Count(static text => text.StartsWith("finished", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AFaultGoesToTheListenerAndTheNextRequestRunsAgain()
    {
        _ = _fixture.Add(Workout(1));
        _platform.Fault = new InvalidOperationException("The platform broke.");

        _sync.RequestSync();
        await _sync.WhenIdleAsync().WaitAsync(Cancel);
        _platform.Fault = null;
        _sync.RequestSync();
        await _sync.WhenIdleAsync().WaitAsync(Cancel);

        Assert.Contains("fault InvalidOperationException", _fixture.Listener.Events, StringComparer.Ordinal);
        Assert.Equal(HealthExportState.UpToDate, _sync.Status.Export);
    }

    [Fact]
    public async Task AFailedAttemptStartsATimerForItsNextAttemptTime()
    {
        _ = _fixture.Add(Workout(1));
        _platform.UpsertFailures.Enqueue(HealthFailure.Transient);
        _sync.RequestSync();
        await _sync.WhenIdleAsync().WaitAsync(Cancel);
        Assert.Equal(1, _fixture.Clock.ActiveTimers);

        _fixture.Clock.Advance(TimeSpan.FromSeconds(29));
        await _sync.WhenIdleAsync().WaitAsync(Cancel);
        Assert.Equal(1, _platform.WriteCalls);
        _fixture.Clock.Advance(TimeSpan.FromSeconds(1));
        await _sync.WhenIdleAsync().WaitAsync(Cancel);

        Assert.Equal(2, _platform.WriteCalls);
        Assert.Equal(HealthExportState.UpToDate, _sync.Status.Export);
        Assert.Equal(0, _fixture.Clock.ActiveTimers);
    }

    [Fact]
    public async Task ADisposedSyncIgnoresARequest()
    {
        _sync.Dispose();

        _sync.RequestSync();
        await _sync.WhenIdleAsync().WaitAsync(Cancel);

        Assert.Equal(0, _platform.AccessChecks);
        Assert.Equal(HealthExportState.Checking, _sync.Status.Export);
    }
}
