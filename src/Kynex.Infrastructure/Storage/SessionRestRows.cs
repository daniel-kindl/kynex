using System;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes the rest timer of a session in the transaction of a session unit.</summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class SessionRestRows(Func<SqliteCommand> createCommand)
{
    public RestTimer? Read(string sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT activity_id, started_utc, duration_seconds FROM session_rest WHERE session_id = $id;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read()
            ? StoredRest.Read(reader, StoredValue.ToInstant(reader.GetString(1)))
            : null;
    }

    public void Delete(string sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM session_rest WHERE session_id = $id;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.ExecuteNonQuery();
    }

    public void Save(string sessionId, RestTimer rest)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO session_rest (session_id, activity_id, started_utc, duration_seconds) "
            + "VALUES ($session, $activity, $started, $duration);";
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$activity", StoredValue.ToText(rest.ActivityId));
        _ = command.Parameters.AddWithValue("$started", StoredValue.ToText(rest.StartedAt));
        _ = command.Parameters.AddWithValue("$duration", StoredRest.Seconds(rest));
        _ = command.ExecuteNonQuery();
    }
}
