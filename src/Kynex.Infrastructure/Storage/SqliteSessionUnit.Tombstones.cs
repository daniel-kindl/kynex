using System;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Deletes workouts and keeps their tombstones inside the transaction of the unit.</summary>
internal sealed partial class SqliteSessionUnit
{
    /// <inheritdoc/>
    public void Delete(WorkoutTombstone tombstone)
    {
        ArgumentNullException.ThrowIfNull(tombstone);
        using SqliteCommand command = CreateCommand();

        // The tombstone comes first: the triggers on heart_rate_entry and session_zone_view let a delete through only for a tombstone.
        // The rows that refer to a row go before it.
        command.CommandText =
            "INSERT INTO workout_tombstone (session_id, revision, deleted_utc) VALUES ($id, $revision, $deleted);"
            + "DELETE FROM heart_rate_entry WHERE session_id = $id;"
            + "DELETE FROM heart_rate_summary WHERE session_id = $id;"
            + "DELETE FROM session_zone_view WHERE session_id = $id;"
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
}
