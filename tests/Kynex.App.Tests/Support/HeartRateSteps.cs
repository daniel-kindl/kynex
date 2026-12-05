using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;

namespace Kynex.App.Tests.Support;

/// <summary>Steps that drive the heart rate capture of a test workspace.</summary>
internal static class HeartRateSteps
{
    /// <summary>
    /// Completes the last connect attempt and waits until the capture handled it. The capture gets the result through
    /// a continuation, which can run on another thread when the test host is busy.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <returns>A task that completes when the capture left the connecting state.</returns>
    public static async Task ConnectAsync(this TestWorkspace workspace)
    {
        workspace.HeartRateSource.LastAttempt.Succeed();
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(TestWorkspace.Cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (workspace.Services.HeartRate.State.Status is HeartRateStatus.Connecting or HeartRateStatus.Reconnecting)
        {
            await Task.Delay(1, timeout.Token).ConfigureAwait(false);
        }
    }
}
