using System;
using System.Collections.Generic;
using System.Globalization;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Backup;

/// <summary>The SQL of a restore that the session unit does not have. Each statement is one literal in its own method.</summary>
/// <param name="createCommand">Creates a command in the transaction of the restore.</param>
internal sealed class RestoreRows(Func<SqliteCommand> createCommand)
{
    /// <summary>Removes each stored heart rate summary. A summary is derived data, and a read makes it again (#101).</summary>
    public void ClearHeartRateSummaries()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM heart_rate_summary;";
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Reads the highest revision that the Health Connect sync knows for each workout.</summary>
    /// <returns>The revisions by workout.</returns>
    public Dictionary<Guid, long> ListKnownRevisions()
    {
        Dictionary<Guid, long> known = [];
        using (SqliteCommand command = createCommand())
        {
            command.CommandText = "SELECT session_id, exported_revision FROM health_export;";
            Collect(command, known);
        }

        using (SqliteCommand command = createCommand())
        {
            command.CommandText = "SELECT session_id, revision FROM health_queue;";
            Collect(command, known);
        }

        return known;
    }

    /// <summary>Tells whether another workout has an activity or a set with one of the identifiers.</summary>
    /// <param name="sessionId">The workout that gets the identifiers.</param>
    /// <param name="childIds">The activity and set identifiers as a JSON array.</param>
    /// <returns>True when another workout has one of the identifiers.</returns>
    public bool IsChildIdTaken(Guid sessionId, string childIds)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT EXISTS (SELECT 1 FROM session_activity WHERE session_id <> $session AND id IN (SELECT value FROM json_each($ids))) "
            + "OR EXISTS (SELECT 1 FROM working_set AS w JOIN session_activity AS a ON a.id = w.activity_id "
            + "WHERE a.session_id <> $session AND w.id IN (SELECT value FROM json_each($ids)));";
        _ = command.Parameters.AddWithValue("$session", StoredValue.ToText(sessionId));
        _ = command.Parameters.AddWithValue("$ids", childIds);
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) != 0;
    }

    /// <summary>Keeps a tombstone. A tombstone that the store has stays as it is.</summary>
    /// <param name="tombstone">The tombstone.</param>
    public void InsertTombstone(WorkoutTombstone tombstone)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO workout_tombstone (session_id, revision, deleted_utc) VALUES ($id, $revision, $deleted) ON CONFLICT (session_id) DO NOTHING;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(tombstone.SessionId));
        _ = command.Parameters.AddWithValue("$revision", tombstone.Revision);
        _ = command.Parameters.AddWithValue("$deleted", StoredValue.ToText(tombstone.DeletedAt));
        _ = command.ExecuteNonQuery();
    }

    /// <summary>
    /// Removes the tombstone that a restore wrote only to replace the rows of a workout. The triggers let the delete of a
    /// ledger through only with a tombstone.
    /// </summary>
    /// <param name="sessionId">The workout.</param>
    public void DeleteTombstone(Guid sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM workout_tombstone WHERE session_id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(sessionId));
        StoredValue.RequireOneRow(command);
    }

    /// <summary>Deletes a custom exercise. The workouts keep their snapshots of it.</summary>
    /// <param name="exerciseId">The exercise.</param>
    public void DeleteCustomExercise(Guid exerciseId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM custom_exercise WHERE id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(exerciseId));
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Deletes the display units, so Kynex uses the default.</summary>
    public void DeleteDisplayUnits()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM display_setting;";
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Deletes the global rest default, so Kynex uses the shipped default.</summary>
    public void DeleteGlobalRest()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM training_setting;";
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Deletes the zone settings, so Kynex uses the default.</summary>
    public void DeleteZoneSettings()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM heart_rate_zone_setting;";
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Deletes each rest override of an exercise.</summary>
    public void DeleteExerciseRests()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM exercise_rest;";
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Deletes each favorite.</summary>
    public void DeleteFavorites()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM favorite_exercise;";
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Writes the marker of a restore.</summary>
    /// <param name="restoreId">The restore.</param>
    /// <param name="mode">The mode text.</param>
    /// <param name="restoredAt">The time of the restore.</param>
    public void WriteMarker(Guid restoreId, string mode, DateTimeOffset restoredAt)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO restore_marker (id, restore_id, mode, restored_utc) VALUES (1, $restore, $mode, $restored) "
            + "ON CONFLICT (id) DO UPDATE SET restore_id = excluded.restore_id, mode = excluded.mode, restored_utc = excluded.restored_utc;";
        _ = command.Parameters.AddWithValue("$restore", StoredValue.ToText(restoreId));
        _ = command.Parameters.AddWithValue("$mode", mode);
        _ = command.Parameters.AddWithValue("$restored", StoredValue.ToText(restoredAt));
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Reads the marker of the last restore.</summary>
    /// <returns>The restore, or null when the store got no restore.</returns>
    public Guid? ReadMarker()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT restore_id FROM restore_marker WHERE id = 1;";
        return command.ExecuteScalar() is string id ? Guid.Parse(id) : null;
    }

    /// <summary>Runs the SQLite integrity check and the foreign key check.</summary>
    /// <returns>True when both checks find no problem.</returns>
    public bool IsSound()
    {
        using (SqliteCommand command = createCommand())
        {
            command.CommandText = "PRAGMA integrity_check;";
            if (command.ExecuteScalar() is not string result || !string.Equals(result, "ok", StringComparison.Ordinal))
            {
                return false;
            }
        }

        using SqliteCommand keys = createCommand();
        keys.CommandText = "PRAGMA foreign_key_check;";
        using SqliteDataReader reader = keys.ExecuteReader();
        return !reader.Read();
    }

    private static void Collect(SqliteCommand command, Dictionary<Guid, long> known)
    {
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            Guid id = Guid.Parse(reader.GetString(0));
            known[id] = Math.Max(known.GetValueOrDefault(id), reader.GetInt64(1));
        }
    }
}
