using Kynex.Core.Training;

namespace Kynex.Core.HeartRate;

/// <summary>
/// Receives the outcomes of the heart rate capture for the log. No call carries a heart rate value, a sensor address,
/// a sensor name or a payload.
/// </summary>
public interface IHeartRateCaptureListener
{
    /// <summary>Reports a status change.</summary>
    /// <param name="previous">The status before.</param>
    /// <param name="current">The new status.</param>
    void OnStatusChanged(HeartRateStatus previous, HeartRateStatus current);

    /// <summary>Reports the outcome of a connect attempt.</summary>
    /// <param name="outcome">The outcome.</param>
    void OnConnectAttempt(HeartRateConnectOutcome outcome);

    /// <summary>Reports the counts of a recording when it stops.</summary>
    /// <param name="counts">The counts.</param>
    void OnStopped(HeartRateCounts counts);

    /// <summary>Reports that the store did not commit an entry. The capture goes on.</summary>
    /// <param name="exception">The store failure.</param>
    void OnStoreFailed(WorkoutStoreException exception);
}
