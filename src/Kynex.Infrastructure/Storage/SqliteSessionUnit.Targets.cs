using System;
using System.Collections.Generic;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes the targets of session activities inside the transaction of the unit.</summary>
internal sealed partial class SqliteSessionUnit
{
    /// <summary>Reads target rows: the activity in column 0, the form in column 2 and the values in columns 3 to 5.</summary>
    /// <param name="command">The query.</param>
    /// <returns>The targets of each activity, in order.</returns>
    internal static Dictionary<string, List<SetMeasurement>> ReadTargets(SqliteCommand command)
    {
        using SqliteDataReader reader = command.ExecuteReader();
        Dictionary<string, List<SetMeasurement>> targets = [with(StringComparer.Ordinal)];
        while (reader.Read())
        {
            string activityId = reader.GetString(0);
            if (!targets.TryGetValue(activityId, out List<SetMeasurement>? activityTargets))
            {
                activityTargets = [];
                targets.Add(activityId, activityTargets);
            }

            activityTargets.Add(ReadMeasurement(reader));
        }

        return targets;
    }

    private Dictionary<string, List<SetMeasurement>> ReadSessionTargets(string sessionId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT t.activity_id, t.ordinal, a.measurement_form, t.weight_kilograms, t.repetitions, t.duration_seconds "
            + "FROM session_target AS t JOIN session_activity AS a ON a.id = t.activity_id "
            + "WHERE a.session_id = $id ORDER BY a.ordinal, t.ordinal;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        return ReadTargets(command);
    }

    /// <summary>
    /// Deletes the stored targets of the activities that a session no longer has. The targets of a kept activity
    /// do not change after the activity is created, so the save does not write them again.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="keptActivityIds">The activities of the session, as a JSON array.</param>
    private void DeleteRemovedSessionTargets(string sessionId, string keptActivityIds)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "DELETE FROM session_target "
            + "WHERE activity_id IN (SELECT id FROM session_activity WHERE session_id = $id) "
            + "AND activity_id NOT IN (SELECT value FROM json_each($kept));";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.Parameters.AddWithValue("$kept", keptActivityIds);
        _ = command.ExecuteNonQuery();
    }

    private void SaveSessionTarget(string activityId, int ordinal, SetMeasurement target)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "INSERT INTO session_target (activity_id, ordinal, weight_kilograms, repetitions, duration_seconds) "
            + "VALUES ($activity, $ordinal, $weight, $repetitions, $duration) "
            + "ON CONFLICT (activity_id, ordinal) DO NOTHING;";
        _ = command.Parameters.AddWithValue("$activity", activityId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        AddMeasurement(command, target);
        _ = command.ExecuteNonQuery();
    }
}
