using System;
using System.Collections.Generic;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Tests;

/// <summary>Collects what the capture reports to the log.</summary>
internal sealed class RecordingCaptureListener : IHeartRateCaptureListener
{
    public List<(HeartRateStatus Previous, HeartRateStatus Current)> StatusChanges { get; } = [];

    public List<HeartRateConnectOutcome> Connections { get; } = [];

    public List<TimeSpan> ReconnectAttempts { get; } = [];

    public List<HeartRateCounts> Stops { get; } = [];

    public List<TimeSpan?> Interruptions { get; } = [];

    public int StoreFailures { get; private set; }

    public List<Exception> Faults { get; } = [];

    public void OnStatusChanged(HeartRateStatus previous, HeartRateStatus current)
    {
        StatusChanges.Add((previous, current));
    }

    public void OnConnectAttempt(HeartRateConnectOutcome outcome)
    {
        Connections.Add(outcome);
    }

    public void OnReconnectAttempt(TimeSpan delay)
    {
        ReconnectAttempts.Add(delay);
    }

    public void OnStopped(HeartRateCounts counts)
    {
        Stops.Add(counts);
    }

    public void OnInterrupted(TimeSpan? outage)
    {
        Interruptions.Add(outage);
    }

    public void OnStoreFailed(WorkoutStoreException exception)
    {
        StoreFailures++;
    }

    public void OnFault(Exception exception)
    {
        Faults.Add(exception);
    }
}
