using System;
using System.Collections.Generic;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Deletes workouts and reads their tombstones inside the transaction of the unit.</summary>
internal sealed partial class SqliteSessionUnit
{
    /// <inheritdoc/>
    public void Delete(WorkoutTombstone tombstone)
    {
        ArgumentNullException.ThrowIfNull(tombstone);
        using SqliteCommand command = CreateCommand();

        // The tombstone comes first: the trigger on heart_rate_entry lets a delete through only for a tombstone.
        // The rows that refer to a row go before it.
        command.CommandText =
            "INSERT INTO workout_tombstone (session_id, revision, deleted_utc) VALUES ($id, $revision, $deleted);"
            + "DELETE FROM heart_rate_entry WHERE session_id = $id;"
            + "DELETE FROM session_rest WHERE session_id = $id;"
            + "DELETE FROM session_target WHERE activity_id IN (SELECT id FROM session_activity WHERE session_id = $id);"
            + "DELETE FROM working_set WHERE activity_id IN (SELECT id FROM session_activity WHERE session_id = $id);"
            + "DELETE FROM session_activity WHERE session_id = $id;"
            + "DELETE FROM session_cardio WHERE session_id = $id;"
            + "DELETE FROM session_active_period WHERE session_id = $id;"
            + "DELETE FROM workout_session WHERE id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(tombstone.SessionId));
        _ = command.Parameters.AddWithValue("$revision", tombstone.Revision);
        _ = command.Parameters.AddWithValue("$deleted", StoredValue.ToText(tombstone.DeletedAt));
        _ = command.ExecuteNonQuery();
    }

    /// <inheritdoc/>
    public IReadOnlyList<WorkoutTombstone> ListTombstones()
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText = "SELECT session_id, revision, deleted_utc FROM workout_tombstone ORDER BY deleted_utc, session_id;";
        using SqliteDataReader reader = command.ExecuteReader();
        List<WorkoutTombstone> tombstones = [];
        while (reader.Read())
        {
            tombstones.Add(new WorkoutTombstone(Guid.Parse(reader.GetString(0)), reader.GetInt64(1), StoredValue.ToInstant(reader.GetString(2))));
        }

        return tombstones;
    }
}
