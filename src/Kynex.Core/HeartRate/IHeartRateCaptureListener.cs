using System;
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

    /// <summary>
    /// Reports that a recording started again after it ended with no stop, for example after the process ended.
    /// </summary>
    /// <param name="outage">
    /// The monotonic time from the last stored entry to the new start, or null when the phone restarted in between, so
    /// that the monotonic times do not compare.
    /// </param>
    void OnInterrupted(TimeSpan? outage);

    /// <summary>
    /// Reports that the store did not commit an entry. The capture goes on. It reports the first failure of an outage
    /// only: the counts at the stop show how many samples were not stored.
    /// </summary>
    /// <param name="exception">The store failure.</param>
    void OnStoreFailed(WorkoutStoreException exception);

    /// <summary>
    /// Reports an unexpected failure of the sensor source or of a state handler. The capture goes on. The message of
    /// the exception can hold sensor data, so a log keeps only its type.
    /// </summary>
    /// <param name="exception">The failure.</param>
    void OnFault(Exception exception);
}
