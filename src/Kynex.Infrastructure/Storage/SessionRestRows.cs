using System;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// Reads and writes the rest timer of a session, the exercise rest overrides and the global rest default in the
/// transaction of a session unit.
/// </summary>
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

    /// <summary>Gives the value for an optional rest column: the seconds, or NULL.</summary>
    /// <param name="rest">The rest, or null.</param>
    /// <returns>The column value.</returns>
    public static object ToColumn(TimeSpan? rest)
    {
        return StoredRest.ToColumn(rest);
    }

    /// <summary>Reads an optional rest column.</summary>
    /// <param name="reader">The reader on the row.</param>
    /// <param name="column">The column with the seconds or NULL.</param>
    /// <returns>The rest, or null.</returns>
    public static TimeSpan? ReadOptional(SqliteDataReader reader, int column)
    {
        return StoredRest.ReadOptional(reader, column);
    }

    public TimeSpan? FindExercise(Guid exerciseId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT rest_seconds FROM exercise_rest WHERE exercise_id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(exerciseId));
        return StoredRest.FromScalar(command.ExecuteScalar());
    }

    public void SaveExercise(Guid exerciseId, TimeSpan? rest)
    {
        if (rest is { } value)
        {
            UpsertExercise(exerciseId, value);
        }
        else
        {
            DeleteExercise(exerciseId);
        }
    }

    public TimeSpan? FindGlobal()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT rest_seconds FROM training_setting WHERE id = 1;";
        return StoredRest.FromScalar(command.ExecuteScalar());
    }

    public void SaveGlobal(TimeSpan rest)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO training_setting (id, rest_seconds) VALUES (1, $seconds) "
            + "ON CONFLICT (id) DO UPDATE SET rest_seconds = excluded.rest_seconds;";
        _ = command.Parameters.AddWithValue("$seconds", StoredRest.ToSeconds(rest));
        _ = command.ExecuteNonQuery();
    }

    private void UpsertExercise(Guid exerciseId, TimeSpan rest)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO exercise_rest (exercise_id, rest_seconds) VALUES ($id, $seconds) "
            + "ON CONFLICT (exercise_id) DO UPDATE SET rest_seconds = excluded.rest_seconds;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(exerciseId));
        _ = command.Parameters.AddWithValue("$seconds", StoredRest.ToSeconds(rest));
        _ = command.ExecuteNonQuery();
    }

    private void DeleteExercise(Guid exerciseId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM exercise_rest WHERE exercise_id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(exerciseId));
        _ = command.ExecuteNonQuery();
    }
}
