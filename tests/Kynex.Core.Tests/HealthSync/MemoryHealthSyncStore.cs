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

    public DateTimeOffset? ConnectedAt { get; private set; }

    public int FailNextCompletes { get; set; }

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
        return Task.FromResult(new HealthExportSnapshot(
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
}
