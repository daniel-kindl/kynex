using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.HealthSync;

/// <summary>
/// Keeps the state of the Health Connect sync in the workout store: the ownership mapping, the persisted retry queue, the
/// first connection, the change token and the imported sessions of other apps. It reads the completed workouts and the
/// tombstones from the workout tables. It never writes them.
/// </summary>
/// <param name="store">The workout store.</param>
public sealed class SqliteHealthSyncStore(SqliteWorkoutStore store) : IHealthSyncStore
{
    private const string READ = "health sync read";
    private const string WRITE = "health sync write";

    /// <inheritdoc/>
    public Task<HealthExportSnapshot> ReadExportAsync(CancellationToken cancellationToken)
    {
        return store.RunAsync(READ, deferred: true, ReadExport, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<HealthWorkoutSource?> ReadWorkoutAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return store.RunAsync(READ, deferred: true, (connection, transaction) => ReadWorkout(connection, transaction, sessionId), cancellationToken);
    }

    /// <inheritdoc/>
    public Task SaveQueueAsync(IReadOnlyList<HealthQueueEntry> queue, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(queue);
        return store.RunAsync(WRITE, deferred: false, (connection, transaction) => ReplaceQueue(connection, transaction, queue), cancellationToken);
    }

    /// <inheritdoc/>
    public Task SaveQueueEntryAsync(HealthQueueEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return store.RunAsync(WRITE, deferred: false, (connection, transaction) => SaveEntry(connection, transaction, entry), cancellationToken);
    }

    /// <inheritdoc/>
    public Task ReserveAsync(Guid sessionId, int heartRateRecords, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(heartRateRecords);
        return store.RunAsync(WRITE, deferred: false, (connection, transaction) => Reserve(connection, transaction, sessionId, heartRateRecords), cancellationToken);
    }

    /// <inheritdoc/>
    public Task CompleteAsync(HealthExportMapping mapping, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        return store.RunAsync(WRITE, deferred: false, (connection, transaction) => Complete(connection, transaction, mapping), cancellationToken);
    }

    /// <inheritdoc/>
    public Task MarkConnectedAsync(DateTimeOffset at, CancellationToken cancellationToken)
    {
        return store.RunAsync(WRITE, deferred: false, (connection, transaction) => MarkConnected(connection, transaction, at), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<HealthImportSnapshot> ReadImportAsync(CancellationToken cancellationToken)
    {
        return store.RunAsync(READ, deferred: true, HealthImportRows.ReadState, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<int> ApplyImportAsync(HealthImportBatch batch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return store.RunAsync(WRITE, deferred: false, (connection, transaction) => HealthImportRows.Apply(connection, transaction, batch), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ImportedSession>> ListImportedAsync(CancellationToken cancellationToken)
    {
        return await store.RunAsync(READ, deferred: true, HealthImportRows.List, cancellationToken).ConfigureAwait(false);
    }

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction transaction)
    {
        SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        return command;
    }

    private static HealthExportSnapshot ReadExport(SqliteConnection connection, SqliteTransaction transaction)
    {
        return new HealthExportSnapshot(
            ReadRevisions(connection, transaction, tombstones: false),
            ReadRevisions(connection, transaction, tombstones: true),
            HealthSyncRows.ReadMappings(connection, transaction),
            HealthSyncRows.ReadQueue(connection, transaction),
            HealthSyncRows.ReadConnected(connection, transaction));
    }

    private static List<LocalRevision> ReadRevisions(SqliteConnection connection, SqliteTransaction transaction, bool tombstones)
    {
        using SqliteCommand command = Command(connection, transaction);
        if (tombstones)
        {
            HealthSyncRows.SelectTombstones(command);
        }
        else
        {
            HealthSyncRows.SelectCompleted(command);
        }

        List<LocalRevision> revisions = [];
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            revisions.Add(new LocalRevision(Guid.Parse(reader.GetString(0)), reader.GetInt64(1)));
        }

        return revisions;
    }

    private static HealthWorkoutSource? ReadWorkout(SqliteConnection connection, SqliteTransaction transaction, Guid sessionId)
    {
        SqliteSessionUnit unit = new(connection, transaction);
        WorkoutSession? session = unit.Find(sessionId);
        if (session is not { State: WorkoutSessionState.Completed })
        {
            return null;
        }

        IReadOnlyList<HeartRateEntry> ledger = unit.ReadHeartRate(sessionId);
        return new HealthWorkoutSource(session, ledger);
    }

    private static bool ReplaceQueue(SqliteConnection connection, SqliteTransaction transaction, IReadOnlyList<HealthQueueEntry> queue)
    {
        using (SqliteCommand clear = Command(connection, transaction))
        {
            HealthSyncRows.ClearQueue(clear);
            _ = clear.ExecuteNonQuery();
        }

        foreach (HealthQueueEntry entry in queue)
        {
            _ = SaveEntry(connection, transaction, entry);
        }

        return true;
    }

    private static bool SaveEntry(SqliteConnection connection, SqliteTransaction transaction, HealthQueueEntry entry)
    {
        using SqliteCommand command = Command(connection, transaction);
        HealthSyncRows.UpsertEntry(command, entry);
        _ = command.ExecuteNonQuery();
        return true;
    }

    private static bool Reserve(SqliteConnection connection, SqliteTransaction transaction, Guid sessionId, int heartRateRecords)
    {
        using SqliteCommand command = Command(connection, transaction);
        HealthSyncRows.Reserve(command, sessionId, heartRateRecords);
        _ = command.ExecuteNonQuery();
        return true;
    }

    private static bool Complete(SqliteConnection connection, SqliteTransaction transaction, HealthExportMapping mapping)
    {
        using SqliteCommand command = Command(connection, transaction);
        HealthSyncRows.Complete(command, mapping);
        _ = command.ExecuteNonQuery();
        return true;
    }

    private static bool MarkConnected(SqliteConnection connection, SqliteTransaction transaction, DateTimeOffset at)
    {
        using SqliteCommand command = Command(connection, transaction);
        HealthSyncRows.MarkConnected(command, at);
        _ = command.ExecuteNonQuery();
        return true;
    }
}
