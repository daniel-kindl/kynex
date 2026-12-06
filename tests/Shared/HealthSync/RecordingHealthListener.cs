using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Kynex.Core.HealthSync;

namespace Kynex.Tests;

/// <summary>Keeps each sync event as text, in order.</summary>
internal sealed class RecordingHealthListener : IHealthSyncListener
{
    private readonly Lock _gate = new();
    private readonly List<string> _events = [];

    public IReadOnlyList<string> Events
    {
        get
        {
            lock (_gate)
            {
                return [.. _events];
            }
        }
    }

    public HealthSyncStatus? LastStatus { get; private set; }

    public HealthRunCounts? LastCounts { get; private set; }

    public void OnAccessChanged(HealthAccess access)
    {
        Add($"access {access.IsAvailable} {access.Granted}");
    }

    public void OnAttemptFailed(HealthQueueOperation operation, int attempt, HealthFailure failure, TimeSpan retryIn)
    {
        Add(string.Create(CultureInfo.InvariantCulture, $"attempt-failed {operation} {attempt} {failure} {retryIn.TotalSeconds}"));
    }

    public void OnRetrySucceeded(HealthQueueOperation operation, int failedAttempts)
    {
        Add(string.Create(CultureInfo.InvariantCulture, $"retry-succeeded {operation} {failedAttempts}"));
    }

    public void OnTerminalFailure(HealthQueueOperation operation, int attempts, HealthFailure failure)
    {
        Add(string.Create(CultureInfo.InvariantCulture, $"terminal {operation} {attempts} {failure}"));
    }

    public void OnImportFailed(int attempt, HealthFailure failure, TimeSpan retryIn)
    {
        Add(string.Create(CultureInfo.InvariantCulture, $"import-failed {attempt} {failure} {retryIn.TotalSeconds}"));
    }

    public void OnResync()
    {
        Add("resync");
    }

    public void OnStoreFailed(Exception exception)
    {
        Add("store-failed " + exception.GetType().Name);
    }

    public void OnFault(Exception exception)
    {
        Add("fault " + exception.GetType().Name);
    }

    public void OnRunFinished(HealthSyncStatus status, HealthRunCounts counts)
    {
        LastStatus = status;
        LastCounts = counts;
        Add($"finished {status.Export}");
    }

    private void Add(string text)
    {
        lock (_gate)
        {
            _events.Add(text);
        }
    }
}
