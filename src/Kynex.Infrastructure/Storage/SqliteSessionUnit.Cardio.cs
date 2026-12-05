using System;
using System.Collections.Generic;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>The cardio activities of a session. A cardio activity shares the activity order with the strength activities.</summary>
internal sealed partial class SqliteSessionUnit
{
    private List<(long Ordinal, SessionActivity Activity)> ReadCardioActivities(string sessionId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT id, ordinal, cardio_type, distance_metres, resistance_level FROM session_cardio "
            + "WHERE session_id = $id ORDER BY ordinal;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        List<(long Ordinal, SessionActivity Activity)> activities = [];
        while (reader.Read())
        {
            activities.Add((reader.GetInt64(1), new SessionActivity(Guid.Parse(reader.GetString(0)), StoredCardio.Read(reader))));
        }

        return activities;
    }

    private void DeleteRemovedCardio(string sessionId, string keptActivityIds)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "DELETE FROM session_cardio "
            + "WHERE session_id = $id AND id NOT IN (SELECT value FROM json_each($kept));";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.Parameters.AddWithValue("$kept", keptActivityIds);
        _ = command.ExecuteNonQuery();
    }

    private void ParkCardioOrdinals(string sessionId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText = "UPDATE session_cardio SET ordinal = -1 - ordinal WHERE session_id = $id;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.ExecuteNonQuery();
    }

    private void SaveCardio(string sessionId, int ordinal, Guid activityId, CardioEntry cardio)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "INSERT INTO session_cardio (id, session_id, ordinal, cardio_type, distance_metres, resistance_level) "
            + "VALUES ($id, $session, $ordinal, $type, $distance, $resistance) "
            + "ON CONFLICT (id) DO UPDATE SET ordinal = excluded.ordinal, cardio_type = excluded.cardio_type, "
            + "distance_metres = excluded.distance_metres, resistance_level = excluded.resistance_level "
            + "WHERE session_cardio.session_id = excluded.session_id;";
        _ = command.Parameters.AddWithValue("$id", ToText(activityId));
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        _ = command.Parameters.AddWithValue("$type", StoredCardio.ToText(cardio.Type));
        _ = command.Parameters.AddWithValue("$distance", StoredCardio.DistanceValue(cardio));
        _ = command.Parameters.AddWithValue("$resistance", StoredCardio.ResistanceValue(cardio));
        RequireOneRow(command);
    }
}
