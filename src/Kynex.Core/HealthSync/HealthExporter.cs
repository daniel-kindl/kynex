using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.HealthSync;

/// <summary>
/// Sends the due entries of the sync queue to Health Connect (R-030, R-031, R-033). A write reserves the heart rate
/// records first, then writes, then deletes the heart rate records that the new revision does not need. A confirmed
/// change updates the mapping and removes its entry in one transaction.
/// </summary>
/// <param name="platform">The Health Connect port.</param>
/// <param name="store">The durable sync state.</param>
/// <param name="clock">The clock.</param>
/// <param name="listener">Receives the retry outcomes and the terminal failures.</param>
internal sealed class HealthExporter(IHealthRecordSync platform, IHealthSyncStore store, TimeProvider clock, IHealthSyncListener listener)
{
    /// <summary>
    /// Sends each due entry. A permission denial blocks the run and counts no attempt. A transient failure stops the run,
    /// because the next entries would fail too. A refused entry becomes terminal, and the next entries go on.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="force">True to also send the entries that wait or that Health Connect refused.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>A task that completes when the run sent each entry that it can.</returns>
    public async Task ExportAsync(HealthExportRun run, bool force, CancellationToken cancellationToken)
    {
        DateTimeOffset now = clock.GetUtcNow();
        foreach (HealthQueueEntry entry in run.Queue.ToArray())
        {
            if (!force && (entry.IsTerminal || entry.NextAttemptAt > now))
            {
                continue;
            }

            HealthFailure failure = entry.Operation == HealthQueueOperation.Upsert
                ? await UpsertAsync(run, entry, cancellationToken).ConfigureAwait(false)
                : await DeleteAsync(run, entry, cancellationToken).ConfigureAwait(false);
            if (failure == HealthFailure.PermissionDenied)
            {
                run.Blocked = true;
                return;
            }

            if (failure != HealthFailure.None)
            {
                await FailAsync(run, entry, failure, cancellationToken).ConfigureAwait(false);
                if (failure != HealthFailure.Rejected)
                {
                    return;
                }
            }
        }
    }

    private async Task<HealthFailure> UpsertAsync(HealthExportRun run, HealthQueueEntry entry, CancellationToken cancellationToken)
    {
        HealthWorkoutSource? source = await store.ReadWorkoutAsync(entry.SessionId, cancellationToken).ConfigureAwait(false);
        if (source is null)
        {
            // The workout was deleted after the plan. The next run deletes its records.
            return HealthFailure.None;
        }

        WorkoutExport export = HealthRecordMapping.Map(source.Session, source.Ledger);
        int count = export.HeartRate.Count;
        HealthExportMapping? before = run.Mappings.GetValueOrDefault(entry.SessionId);
        int reserved = Math.Max(before?.HeartRateRecords ?? 0, count);
        await store.ReserveAsync(entry.SessionId, count, cancellationToken).ConfigureAwait(false);
        run.Mappings[entry.SessionId] = new HealthExportMapping(entry.SessionId, before?.ExportedRevision ?? 0, reserved, Deleted: false);
        HealthFailure failure = await platform.UpsertAsync(export.Records, cancellationToken).ConfigureAwait(false);
        if (failure == HealthFailure.None && reserved > count)
        {
            IReadOnlyList<OwnedRecordKey> obsolete = HealthRecordMapping.HeartRateKeys(entry.SessionId, count, reserved);
            failure = await platform.DeleteAsync(obsolete, cancellationToken).ConfigureAwait(false);
        }

        if (failure == HealthFailure.None)
        {
            await CompleteAsync(run, entry, new HealthExportMapping(entry.SessionId, export.Revision, count, Deleted: false), cancellationToken).ConfigureAwait(false);
            run.Exported++;
        }

        return failure;
    }

    private async Task<HealthFailure> DeleteAsync(HealthExportRun run, HealthQueueEntry entry, CancellationToken cancellationToken)
    {
        int records = run.Mappings.GetValueOrDefault(entry.SessionId)?.HeartRateRecords ?? 0;
        HealthFailure failure = await platform.DeleteAsync(HealthRecordMapping.Keys(entry.SessionId, records), cancellationToken).ConfigureAwait(false);
        if (failure == HealthFailure.None)
        {
            await CompleteAsync(run, entry, new HealthExportMapping(entry.SessionId, entry.Revision, 0, Deleted: true), cancellationToken).ConfigureAwait(false);
            run.Deleted++;
        }

        return failure;
    }

    private async Task CompleteAsync(HealthExportRun run, HealthQueueEntry entry, HealthExportMapping mapping, CancellationToken cancellationToken)
    {
        await store.CompleteAsync(mapping, cancellationToken).ConfigureAwait(false);
        run.Mappings[entry.SessionId] = mapping;
        _ = run.Queue.Remove(entry);
        if (entry.Attempts > 0)
        {
            listener.OnRetrySucceeded(entry.Operation, entry.Attempts);
        }
    }

    private async Task FailAsync(HealthExportRun run, HealthQueueEntry entry, HealthFailure failure, CancellationToken cancellationToken)
    {
        int attempts = entry.Attempts + 1;
        bool terminal = failure == HealthFailure.Rejected;
        TimeSpan delay = HealthRetry.Delay(attempts);
        HealthQueueEntry failed = entry with
        {
            Attempts = attempts,
            NextAttemptAt = terminal ? null : clock.GetUtcNow() + delay,
            LastFailure = failure,
            IsTerminal = terminal,
        };
        await store.SaveQueueEntryAsync(failed, cancellationToken).ConfigureAwait(false);
        run.Queue[run.Queue.IndexOf(entry)] = failed;
        if (terminal)
        {
            listener.OnTerminalFailure(entry.Operation, attempts, failure);
        }
        else
        {
            listener.OnAttemptFailed(entry.Operation, attempts, failure, delay);
        }
    }
}
