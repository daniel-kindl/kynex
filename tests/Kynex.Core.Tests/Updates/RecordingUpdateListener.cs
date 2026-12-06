using System;
using System.Collections.Generic;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>Records the events of the update checker.</summary>
internal sealed class RecordingUpdateListener : IUpdateCheckListener
{
    public List<RejectedRelease> Rejected { get; } = [];

    public List<LedgerObservation> Ledgers { get; } = [];

    public List<string> StoreFailures { get; } = [];

    public List<(UpdateCheckTrigger Trigger, UpdateStatus Status)> Finished { get; } = [];

    public void OnReleaseRejected(RejectedRelease release)
    {
        Rejected.Add(release);
    }

    public void OnLedgerObserved(LedgerObservation observation)
    {
        Ledgers.Add(observation);
    }

    public void OnStoreFailed(string operation, Exception exception)
    {
        StoreFailures.Add(operation);
    }

    public void OnCheckFinished(UpdateCheckTrigger trigger, UpdateStatus status)
    {
        Finished.Add((trigger, status));
    }
}
