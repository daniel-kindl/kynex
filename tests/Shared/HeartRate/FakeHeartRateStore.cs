using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Tests;

/// <summary>An in-memory heart rate store. It can fail the next appends.</summary>
internal sealed class FakeHeartRateStore : IHeartRateStore
{
    private readonly Dictionary<Guid, List<HeartRateEntry>> _ledgers = [];

    public HeartRateSensor? Preferred { get; set; }

    public int FailNextAppends { get; set; }

    /// <summary>Runs before each append, for example to move a manual clock while the store writes.</summary>
    public Action? OnAppend { get; set; }

    public IReadOnlyList<HeartRateEntry> Ledger(Guid sessionId)
    {
        return _ledgers.TryGetValue(sessionId, out List<HeartRateEntry>? ledger) ? ledger : [];
    }

    public Task AppendAsync(Guid sessionId, HeartRateEntry entry, CancellationToken cancellationToken)
    {
        OnAppend?.Invoke();
        if (FailNextAppends > 0)
        {
            FailNextAppends--;
            throw new WorkoutStoreException("The test store failed.");
        }

        if (!_ledgers.TryGetValue(sessionId, out List<HeartRateEntry>? ledger))
        {
            ledger = [];
            _ledgers[sessionId] = ledger;
        }

        ledger.Add(entry);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<HeartRateEntry>> ReadAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyList<HeartRateEntry>>([.. Ledger(sessionId)]);
    }

    public Task<HeartRateEntry?> FindLastAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        IReadOnlyList<HeartRateEntry> ledger = Ledger(sessionId);
        return Task.FromResult(ledger.Count > 0 ? ledger[^1] : null);
    }

    public Task<HeartRateSensor?> FindPreferredAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(Preferred);
    }

    public Task SavePreferredAsync(HeartRateSensor sensor, CancellationToken cancellationToken)
    {
        Preferred = sensor;
        return Task.CompletedTask;
    }

    public Task ForgetPreferredAsync(CancellationToken cancellationToken)
    {
        Preferred = null;
        return Task.CompletedTask;
    }
}
