using System;
using System.Collections.Generic;
using System.IO;
using Kynex.Core.HealthSync;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.HealthSync;

/// <summary>The SQL and the row conversions of the import tables. Each statement is one literal.</summary>
internal static class HealthImportRows
{
    public static HealthImportSnapshot ReadState(SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = Command(connection, transaction);
        command.CommandText =
            "SELECT (SELECT change_token FROM health_sync_state WHERE id = 1), "
            + "coalesce((SELECT history_limited FROM health_sync_state WHERE id = 1), 0), "
            + "(SELECT count(*) FROM health_import);";
        using SqliteDataReader reader = command.ExecuteReader();
        _ = reader.Read();
        return new HealthImportSnapshot(reader.IsDBNull(0) ? null : reader.GetString(0), reader.GetInt64(1) == 1, reader.GetInt32(2));
    }

    /// <summary>Writes the projections, removes the deleted ones and saves the token, in the transaction of the connection.</summary>
    /// <param name="connection">The connection.</param>
    /// <param name="transaction">The transaction.</param>
    /// <param name="batch">The changes.</param>
    /// <returns>The number of removed projections.</returns>
    public static int Apply(SqliteConnection connection, SqliteTransaction transaction, HealthImportBatch batch)
    {
        foreach (ImportedSession session in batch.Upserted)
        {
            using SqliteCommand upsert = Command(connection, transaction);
            Upsert(upsert, session);
            _ = upsert.ExecuteNonQuery();
        }

        int removed = 0;
        foreach (string recordId in batch.DeletedRecordIds)
        {
            using SqliteCommand delete = Command(connection, transaction);
            Delete(delete, recordId);
            removed += delete.ExecuteNonQuery();
        }

        using SqliteCommand state = Command(connection, transaction);
        SaveToken(state, batch.ChangeToken, batch.HistoryLimited);
        _ = state.ExecuteNonQuery();
        return removed;
    }

    public static List<ImportedSession> List(SqliteConnection connection, SqliteTransaction transaction)
    {
        using SqliteCommand command = Command(connection, transaction);
        command.CommandText =
            "SELECT origin_package, record_id, app_label, start_utc, end_utc, utc_offset_minutes, exercise_type, last_modified_utc "
            + "FROM health_import ORDER BY start_utc DESC, origin_package, record_id;";
        List<ImportedSession> sessions = [];
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            sessions.Add(new ImportedSession(
                reader.GetString(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                new HealthInterval(StoredValue.ToInstant(reader.GetString(3)), StoredValue.ToInstant(reader.GetString(4))),
                reader.IsDBNull(5) ? null : TimeSpan.FromMinutes(reader.GetInt32(5)),
                ExerciseType(reader.GetInt32(6)),
                StoredValue.ToInstant(reader.GetString(7))));
        }

        return sessions;
    }

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction transaction)
    {
        SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        return command;
    }

    private static void Upsert(SqliteCommand command, ImportedSession session)
    {
        command.CommandText =
            "INSERT INTO health_import (origin_package, record_kind, record_id, app_label, start_utc, end_utc, utc_offset_minutes, exercise_type, last_modified_utc) "
            + "VALUES ($package, 0, $record, $label, $start, $end, $offset, $type, $modified) "
            + "ON CONFLICT (origin_package, record_kind, record_id) DO UPDATE SET app_label = excluded.app_label, "
            + "start_utc = excluded.start_utc, end_utc = excluded.end_utc, utc_offset_minutes = excluded.utc_offset_minutes, "
            + "exercise_type = excluded.exercise_type, last_modified_utc = excluded.last_modified_utc;";
        _ = command.Parameters.AddWithValue("$package", session.OriginPackage);
        _ = command.Parameters.AddWithValue("$record", session.RecordId);
        _ = command.Parameters.AddWithValue("$label", (object?)session.AppLabel ?? DBNull.Value);
        _ = command.Parameters.AddWithValue("$start", StoredValue.ToText(session.Time.Start));
        _ = command.Parameters.AddWithValue("$end", StoredValue.ToText(session.Time.End));
        _ = command.Parameters.AddWithValue("$offset", session.UtcOffset is { } offset ? (int)offset.TotalMinutes : DBNull.Value);
        _ = command.Parameters.AddWithValue("$type", (int)session.ExerciseType);
        _ = command.Parameters.AddWithValue("$modified", StoredValue.ToText(session.LastModified));
    }

    private static void Delete(SqliteCommand command, string recordId)
    {
        command.CommandText = "DELETE FROM health_import WHERE record_id = $record;";
        _ = command.Parameters.AddWithValue("$record", recordId);
    }

    private static void SaveToken(SqliteCommand command, string token, bool historyLimited)
    {
        command.CommandText =
            "INSERT INTO health_sync_state (id, change_token, history_limited) VALUES (1, $token, $limited) "
            + "ON CONFLICT (id) DO UPDATE SET change_token = excluded.change_token, history_limited = excluded.history_limited;";
        _ = command.Parameters.AddWithValue("$token", token);
        _ = command.Parameters.AddWithValue("$limited", historyLimited ? 1 : 0);
    }

    private static HealthExerciseType ExerciseType(int value)
    {
        HealthExerciseType type = (HealthExerciseType)value;
        return Enum.IsDefined(type) ? type : throw new InvalidDataException("The stored exercise type is unknown.");
    }
}
