using System;

namespace Kynex.Core.HealthSync;

/// <summary>
/// Receives the diagnostic events of the Health Connect sync: the permission state, the retry outcomes and the terminal
/// failure categories. An event has no record ID, no workout ID and no health data.
/// </summary>
public interface IHealthSyncListener
{
    /// <summary>Reports that the availability or the granted permissions changed since the last report.</summary>
    /// <param name="access">The new access.</param>
    void OnAccessChanged(HealthAccess access);

    /// <summary>Reports a failed attempt that the sync tries again.</summary>
    /// <param name="operation">What the attempt asked Health Connect to do.</param>
    /// <param name="attempt">The number of the attempt, from 1.</param>
    /// <param name="failure">The category of the failure.</param>
    /// <param name="retryIn">The wait before the next attempt.</param>
    void OnAttemptFailed(HealthQueueOperation operation, int attempt, HealthFailure failure, TimeSpan retryIn);

    /// <summary>Reports that an attempt succeeded after failed attempts.</summary>
    /// <param name="operation">What the attempt asked Health Connect to do.</param>
    /// <param name="failedAttempts">The failed attempts before the success.</param>
    void OnRetrySucceeded(HealthQueueOperation operation, int failedAttempts);

    /// <summary>Reports that Health Connect refused a change. The sync does not try it again on its own.</summary>
    /// <param name="operation">What the change asked Health Connect to do.</param>
    /// <param name="attempts">The attempts, with the last one.</param>
    /// <param name="failure">The category of the failure.</param>
    void OnTerminalFailure(HealthQueueOperation operation, int attempts, HealthFailure failure);

    /// <summary>Reports a failed read of the import. The import tries again at the next attempt time.</summary>
    /// <param name="attempt">The number of the failed read in a row, from 1.</param>
    /// <param name="failure">The category of the failure.</param>
    /// <param name="retryIn">The wait before the next read.</param>
    void OnImportFailed(int attempt, HealthFailure failure, TimeSpan retryIn);

    /// <summary>
    /// Reports that Health Connect no longer had the changes of the stored token. The import read the sessions of the read
    /// window again, and older changes can be missing.
    /// </summary>
    void OnResync();

    /// <summary>Reports that the local store failed during a sync. The sync stops and tries again at the next trigger.</summary>
    /// <param name="exception">The failure.</param>
    void OnStoreFailed(Exception exception);

    /// <summary>Reports that a sync run failed in a way that the sync did not expect. The next trigger runs again.</summary>
    /// <param name="exception">The failure.</param>
    void OnFault(Exception exception);

    /// <summary>Reports the end of a sync run.</summary>
    /// <param name="status">The status after the run.</param>
    /// <param name="counts">The counts of the run.</param>
    void OnRunFinished(HealthSyncStatus status, HealthRunCounts counts);
}
