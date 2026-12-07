using System;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Infrastructure.Tests.HeartRate;

/// <summary>A listener that ignores each outcome.</summary>
internal sealed class SilentCaptureListener : IHeartRateCaptureListener
{
    public void OnStatusChanged(HeartRateStatus previous, HeartRateStatus current)
    {
    }

    public void OnConnectAttempt(HeartRateConnectOutcome outcome)
    {
    }

    public void OnReconnectAttempt(TimeSpan delay)
    {
    }

    public void OnStopped(HeartRateCounts counts)
    {
    }

    public void OnInterrupted(TimeSpan? outage)
    {
    }

    public void OnStoreFailed(WorkoutStoreException exception)
    {
    }

    public void OnFault(Exception exception)
    {
    }
}
