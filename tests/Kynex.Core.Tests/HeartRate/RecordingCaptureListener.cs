using System.Collections.Generic;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Core.Tests.HeartRate;

/// <summary>Collects what the capture reports to the log.</summary>
internal sealed class RecordingCaptureListener : IHeartRateCaptureListener
{
    public List<(HeartRateStatus Previous, HeartRateStatus Current)> StatusChanges { get; } = [];

    public List<HeartRateConnectOutcome> Connections { get; } = [];

    public List<HeartRateCounts> Stops { get; } = [];

    public int StoreFailures { get; private set; }

    public void OnStatusChanged(HeartRateStatus previous, HeartRateStatus current)
    {
        StatusChanges.Add((previous, current));
    }

    public void OnConnectAttempt(HeartRateConnectOutcome outcome)
    {
        Connections.Add(outcome);
    }

    public void OnStopped(HeartRateCounts counts)
    {
        Stops.Add(counts);
    }

    public void OnStoreFailed(WorkoutStoreException exception)
    {
        StoreFailures++;
    }
}
