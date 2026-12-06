using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.HealthSync;

/// <summary>
/// The durable state of the Health Connect sync in the local store: the ownership mapping, the sync queue and the import
/// state. Each call is one committed transaction. A local workout command never calls it, so the sync cannot fail or
/// hold back a local command (invariant 7).
/// </summary>
public interface IHealthSyncStore
{
    /// <summary>Reads the local state that the export compares.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The completed workouts, the tombstones, the mappings, the queue and the connection time.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<HealthExportSnapshot> ReadExportAsync(CancellationToken cancellationToken);

    /// <summary>Reads a completed workout and its heart rate ledger.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The workout and its ledger, or null when the workout is not completed or does not exist.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<HealthWorkoutSource?> ReadWorkoutAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Replaces each entry of the sync queue.</summary>
    /// <param name="queue">The new entries.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the commit.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    Task SaveQueueAsync(IReadOnlyList<HealthQueueEntry> queue, CancellationToken cancellationToken);

    /// <summary>Writes one entry of the sync queue in place of the entry of its workout.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the commit.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    Task SaveQueueEntryAsync(HealthQueueEntry entry, CancellationToken cancellationToken);

    /// <summary>
    /// Raises the number of heart rate records of a workout that can be in Health Connect to at least a count, before a
    /// write. Creates the mapping with revision 0 when it does not exist.
    /// </summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="heartRateRecords">The number of heart rate records of the next write.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the commit.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    Task ReserveAsync(Guid sessionId, int heartRateRecords, CancellationToken cancellationToken);

    /// <summary>Saves the mapping that Health Connect confirmed and removes the queue entry of the workout, in one transaction.</summary>
    /// <param name="mapping">The confirmed mapping.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the commit.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    Task CompleteAsync(HealthExportMapping mapping, CancellationToken cancellationToken);

    /// <summary>Saves the time at which the sync first saw a granted permission. A later call keeps the first time.</summary>
    /// <param name="at">The time.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the commit.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    Task MarkConnectedAsync(DateTimeOffset at, CancellationToken cancellationToken);

    /// <summary>Reads the stored state of the import.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The change token, the history state and the number of imported sessions.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<HealthImportSnapshot> ReadImportAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Writes the projections of one import step, removes the projections of the deleted sessions and saves the next
    /// change token, in one transaction. A failed commit keeps the old token, so the next run reads the same changes.
    /// </summary>
    /// <param name="batch">The changes.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>The number of removed projections.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    Task<int> ApplyImportAsync(HealthImportBatch batch, CancellationToken cancellationToken);

    /// <summary>Reads each imported session, the newest first.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The imported sessions.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<IReadOnlyList<ImportedSession>> ListImportedAsync(CancellationToken cancellationToken);
}
