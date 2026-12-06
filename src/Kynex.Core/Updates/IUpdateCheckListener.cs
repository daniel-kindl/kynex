using System;

namespace Kynex.Core.Updates;

/// <summary>
/// Receives the diagnostic events of an update check: the discovery and signature outcomes, the ledger outcomes and the
/// result with its retry category and revocation state. The events have no URL, no payload and no health data.
/// </summary>
public interface IUpdateCheckListener
{
    /// <summary>Reports a release that Kynex does not offer.</summary>
    /// <param name="release">The release tag and the reason.</param>
    void OnReleaseRejected(RejectedRelease release);

    /// <summary>Reports a ledger that Kynex read online.</summary>
    /// <param name="observation">The source, the outcome and the sequence.</param>
    void OnLedgerObserved(LedgerObservation observation);

    /// <summary>Reports that the update state store failed.</summary>
    /// <param name="operation">The operation: "load" or "save".</param>
    /// <param name="exception">The failure.</param>
    void OnStoreFailed(string operation, Exception exception);

    /// <summary>Reports the result of a check.</summary>
    /// <param name="trigger">What started the check.</param>
    /// <param name="status">The result.</param>
    void OnCheckFinished(UpdateCheckTrigger trigger, UpdateStatus status);
}
