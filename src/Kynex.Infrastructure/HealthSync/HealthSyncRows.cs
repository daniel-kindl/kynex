using System;
using System.Collections.Generic;
using System.IO;
using Kynex.Core.HealthSync;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.HealthSync;

/// <summary>The SQL and the row conversions of the sync tables. Each statement is one literal.</summary>
internal static class HealthSyncRows
{
    public static void SelectCompleted(SqliteCommand command)
    {
        command.CommandText = "SELECT id, revision FROM workout_session WHERE state = 'completed' ORDER BY id;";
    }

    public static void SelectTombstones(SqliteCommand command)
    {
        command.CommandText = "SELECT session_id, revision FROM workout_tombstone ORDER BY session_id;";
    }

    public static void ClearQueue(SqliteCommand command)
    {
        command.CommandText = "DELETE FROM health_queue;";
    }

    public static void UpsertEntry(SqliteCommand command, HealthQueueEntry entry)
    {
        command.CommandText =
            "INSERT INTO health_queue (session_id, operation, revision, attempts, next_attempt_utc, last_failure, terminal) "
            + "VALUES ($id, $operation, $revision, $attempts, $next, $failure, $terminal) "
            + "ON CONFLICT (session_id) DO UPDATE SET operation = excluded.operation, revision = excluded.revision, "
            + "attempts = excluded.attempts, next_attempt_utc = excluded.next_attempt_utc, "
            + "last_failure = excluded.last_failure, terminal = excluded.terminal;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(entry.SessionId));
        _ = command.Parameters.AddWithValue("$operation", (int)entry.Operation);
        _ = command.Parameters.AddWithValue("$revision", entry.Revision);
        _ = command.Parameters.AddWithValue("$attempts", entry.Attempts);
        _ = command.Parameters.AddWithValue("$next", entry.NextAttemptAt is { } next ? StoredValue.ToText(next) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$failure", (int)entry.LastFailure);
        _ = command.Parameters.AddWithValue("$terminal", entry.IsTerminal ? 1 : 0);
    }

    /// <summary>Raises the reserved heart rate records to at least a count. A new row has no confirmed revision.</summary>
    /// <param name="command">The command.</param>
    /// <param name="sessionId">The workout.</param>
    /// <param name="heartRateRecords">The heart rate records that the next write needs.</param>
    public static void Reserve(SqliteCommand command, Guid sessionId, int heartRateRecords)
    {
        command.CommandText =
            "INSERT INTO health_export (session_id, exported_revision, heart_rate_records, deleted) VALUES ($id, 0, $records, 0) "
            + "ON CONFLICT (session_id) DO UPDATE SET heart_rate_records = max(heart_rate_records, excluded.heart_rate_records), deleted = 0;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(sessionId));
        _ = command.Parameters.AddWithValue("$records", heartRateRecords);
    }

    /// <summary>Saves a confirmed mapping and removes the queue entry of the workout, in the transaction of the command.</summary>
    /// <param name="command">The command.</param>
    /// <param name="mapping">The confirmed mapping.</param>
    public static void Complete(SqliteCommand command, HealthExportMapping mapping)
    {
        command.CommandText =
            "INSERT INTO health_export (session_id, exported_revision, heart_rate_records, deleted) VALUES ($id, $revision, $records, $deleted) "
            + "ON CONFLICT (session_id) DO UPDATE SET exported_revision = excluded.exported_revision, "
            + "heart_rate_records = excluded.heart_rate_records, deleted = excluded.deleted;"
            + "DELETE FROM health_queue WHERE session_id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(mapping.SessionId));
        _ = command.Parameters.AddWithValue("$revision", mapping.ExportedRevision);
        _ = command.Parameters.AddWithValue("$records", mapping.HeartRateRecords);
        _ = command.Parameters.AddWithValue("$deleted", mapping.Deleted ? 1 : 0);
    }

    /// <summary>Saves the first connection. A later connection keeps the first time.</summary>
    /// <param name="command">The command.</param>
    /// <param name="at">The time of the connection.</param>
    public static void MarkConnected(SqliteCommand command, DateTimeOffset at)
    {
        command.CommandText =
            "INSERT INTO health_sync_state (id, connected_utc) VALUES (1, $at) "
            + "ON CONFLICT (id) DO UPDATE SET connected_utc = coalesce(connected_utc, excluded.connected_utc);";
        _ = command.Parameters.AddWithValue("$at", StoredValue.ToText(at));
    }

    public static List<HealthExportMapping> ReadMappings(SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT session_id, exported_revision, heart_rate_records, deleted FROM health_export ORDER BY session_id;";
        List<HealthExportMapping> mappings = [];
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            mappings.Add(new HealthExportMapping(Guid.Parse(reader.GetString(0)), reader.GetInt64(1), reader.GetInt32(2), reader.GetInt64(3) == 1));
        }

        return mappings;
    }

    public static List<HealthQueueEntry> ReadQueue(SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "SELECT session_id, operation, revision, attempts, next_attempt_utc, last_failure, terminal FROM health_queue ORDER BY session_id;";
        List<HealthQueueEntry> queue = [];
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            queue.Add(new HealthQueueEntry(
                Guid.Parse(reader.GetString(0)),
                Known<HealthQueueOperation>(reader.GetInt32(1)),
                reader.GetInt64(2),
                reader.GetInt32(3),
                reader.IsDBNull(4) ? null : StoredValue.ToInstant(reader.GetString(4)),
                Known<HealthFailure>(reader.GetInt32(5)),
                reader.GetInt64(6) == 1));
        }

        return queue;
    }

    public static DateTimeOffset? ReadConnected(SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT connected_utc FROM health_sync_state WHERE id = 1;";
        return command.ExecuteScalar() is string text ? StoredValue.ToInstant(text) : null;
    }

    private static TEnum Known<TEnum>(int value)
        where TEnum : struct, Enum
    {
        TEnum known = (TEnum)Enum.ToObject(typeof(TEnum), value);
        return Enum.IsDefined(known) ? known : throw new InvalidDataException("The stored sync state has an unknown value.");
    }
}
