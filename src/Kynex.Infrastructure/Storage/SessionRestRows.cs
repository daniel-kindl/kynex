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
    /// <summary>Reads the rest timer of a session.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The rest timer, or null when the session has none.</returns>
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

    /// <summary>Deletes the rest timer of a session.</summary>
    /// <param name="sessionId">The session.</param>
    public void Delete(string sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM session_rest WHERE session_id = $id;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Inserts the rest timer of a session. Delete the row before.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="rest">The rest timer.</param>
    public void Save(string sessionId, RestTimer rest)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO session_rest (session_id, activity_id, started_utc, duration_seconds) "
            + "VALUES ($session, $activity, $started, $duration);";
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$activity", StoredValue.ToText(rest.ActivityId));
        _ = command.Parameters.AddWithValue("$started", StoredValue.ToText(rest.StartedAt));
        _ = command.Parameters.AddWithValue("$duration", StoredRest.ToSeconds(rest.Duration));
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Reads the rest override of an exercise.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <returns>The override, or null when the exercise has none.</returns>
    public TimeSpan? FindExercise(Guid exerciseId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT rest_seconds FROM exercise_rest WHERE exercise_id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(exerciseId));
        return StoredRest.FromScalar(command.ExecuteScalar());
    }

    /// <summary>Sets or removes the rest override of an exercise.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <param name="rest">The override, or null to remove it.</param>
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

    /// <summary>Reads the global rest default.</summary>
    /// <returns>The default, or null when the user has not set one.</returns>
    public TimeSpan? FindGlobal()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT rest_seconds FROM training_setting WHERE id = 1;";
        return StoredRest.FromScalar(command.ExecuteScalar());
    }

    /// <summary>Sets the global rest default.</summary>
    /// <param name="rest">The default.</param>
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
