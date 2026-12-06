using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Core.Tests.HealthSync;

/// <summary>
/// An in-memory local store with completed workouts, tombstones and the sync state. A new sync on the same instance acts
/// as a new process on the same store. A test can make the next completions fail.
/// </summary>
internal sealed class MemoryHealthSyncStore : IHealthSyncStore
{
    private readonly Dictionary<Guid, HealthWorkoutSource> _workouts = [];
    private readonly Dictionary<Guid, long> _tombstones = [];
    private readonly Dictionary<Guid, HealthExportMapping> _mappings = [];
    private readonly Dictionary<Guid, HealthQueueEntry> _queue = [];
    private readonly Dictionary<(string Package, string RecordId), ImportedSession> _imported = [];

    public DateTimeOffset? ConnectedAt { get; private set; }

    public int FailNextCompletes { get; set; }

    public int FailNextImports { get; set; }

    /// <summary>Gets or sets a value indicating whether each read of the export state fails.</summary>
    public bool FailReads { get; set; }

    public string? ChangeToken { get; private set; }

    public bool HistoryLimited { get; private set; }

    public IReadOnlyCollection<ImportedSession> Imported => _imported.Values;

    public IReadOnlyDictionary<Guid, HealthQueueEntry> Queue => _queue;

    public IReadOnlyDictionary<Guid, HealthExportMapping> Mappings => _mappings;

    public void Add(WorkoutSession session, params HeartRateEntry[] ledger)
    {
        _workouts[session.Id] = new HealthWorkoutSource(session, ledger);
    }

    public void Delete(Guid sessionId)
    {
        _tombstones[sessionId] = _workouts[sessionId].Session.Revision + 1;
        _ = _workouts.Remove(sessionId);
    }

    public Task<HealthExportSnapshot> ReadExportAsync(CancellationToken cancellationToken)
    {
        return FailReads
            ? throw new WorkoutStoreException("The test store failed.", new InvalidOperationException())
            : Task.FromResult(new HealthExportSnapshot(
                [.. _workouts.Values.Select(static source => new LocalRevision(source.Session.Id, source.Session.Revision))],
                [.. _tombstones.Select(static pair => new LocalRevision(pair.Key, pair.Value))],
                [.. _mappings.Values],
                [.. _queue.Values],
                ConnectedAt));
    }

    public Task<HealthWorkoutSource?> ReadWorkoutAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return Task.FromResult(_workouts.GetValueOrDefault(sessionId));
    }

    public Task SaveQueueAsync(IReadOnlyList<HealthQueueEntry> queue, CancellationToken cancellationToken)
    {
        _queue.Clear();
        foreach (HealthQueueEntry entry in queue)
        {
            _queue[entry.SessionId] = entry;
        }

        return Task.CompletedTask;
    }

    public Task SaveQueueEntryAsync(HealthQueueEntry entry, CancellationToken cancellationToken)
    {
        _queue[entry.SessionId] = entry;
        return Task.CompletedTask;
    }

    public Task ReserveAsync(Guid sessionId, int heartRateRecords, CancellationToken cancellationToken)
    {
        HealthExportMapping mapping = _mappings.GetValueOrDefault(sessionId) ?? new HealthExportMapping(sessionId, 0, 0, Deleted: false);
        _mappings[sessionId] = mapping with { HeartRateRecords = Math.Max(mapping.HeartRateRecords, heartRateRecords) };
        return Task.CompletedTask;
    }

    public Task CompleteAsync(HealthExportMapping mapping, CancellationToken cancellationToken)
    {
        if (FailNextCompletes > 0)
        {
            FailNextCompletes--;
            throw new WorkoutStoreException("The test store failed.", new InvalidOperationException());
        }

        _mappings[mapping.SessionId] = mapping;
        _ = _queue.Remove(mapping.SessionId);
        return Task.CompletedTask;
    }

    public Task MarkConnectedAsync(DateTimeOffset at, CancellationToken cancellationToken)
    {
        ConnectedAt ??= at;
        return Task.CompletedTask;
    }

    public Task<HealthImportSnapshot> ReadImportAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(new HealthImportSnapshot(ChangeToken, HistoryLimited, _imported.Count));
    }

    public Task<int> ApplyImportAsync(HealthImportBatch batch, CancellationToken cancellationToken)
    {
        if (FailNextImports > 0)
        {
            FailNextImports--;
            throw new WorkoutStoreException("The test store failed.", new InvalidOperationException());
        }

        foreach (ImportedSession session in batch.Upserted)
        {
            _imported[(session.OriginPackage, session.RecordId)] = session;
        }

        int removed = 0;
        if (batch.FullReadWindow is { } window)
        {
            HashSet<(string Package, string RecordId)> kept = [.. batch.Upserted.Select(static session => (session.OriginPackage, session.RecordId))];
            foreach ((string Package, string RecordId) key in _imported.Where(pair => pair.Value.Time.Start >= window.Start && pair.Value.Time.Start <= window.End && !kept.Contains(pair.Key)).Select(static pair => pair.Key).ToArray())
            {
                _ = _imported.Remove(key);
                removed++;
            }
        }

        foreach (string recordId in batch.DeletedRecordIds)
        {
            foreach ((string Package, string RecordId) key in _imported.Keys.Where(key => string.Equals(key.RecordId, recordId, StringComparison.Ordinal)).ToArray())
            {
                _ = _imported.Remove(key);
                removed++;
            }
        }

        ChangeToken = batch.ChangeToken;
        HistoryLimited = batch.HistoryLimited;
        return Task.FromResult(removed);
    }

    public Task<IReadOnlyList<ImportedSession>> ListImportedAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyList<ImportedSession>>([.. _imported.Values.OrderByDescending(static session => session.Time.Start)]);
    }
}
