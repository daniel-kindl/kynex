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
            "SELECT id, ordinal, cardio_type, distance_metres, resistance_level, started_utc, stopped_utc FROM session_cardio "
            + "WHERE session_id = $id ORDER BY ordinal;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        List<(long Ordinal, SessionActivity Activity)> activities = [];
        while (reader.Read())
        {
            activities.Add((reader.GetInt64(1), new SessionActivity(Guid.Parse(reader.GetString(0)), StoredCardio.Read(reader), ReadCardioPeriod(reader))));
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

    private void SaveCardio(string sessionId, int ordinal, SessionActivity activity, CardioEntry cardio)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "INSERT INTO session_cardio (id, session_id, ordinal, cardio_type, distance_metres, resistance_level, started_utc, stopped_utc) "
            + "VALUES ($id, $session, $ordinal, $type, $distance, $resistance, $started, $stopped) "
            + "ON CONFLICT (id) DO UPDATE SET ordinal = excluded.ordinal, cardio_type = excluded.cardio_type, "
            + "distance_metres = excluded.distance_metres, resistance_level = excluded.resistance_level, "
            + "started_utc = excluded.started_utc, stopped_utc = excluded.stopped_utc "
            + "WHERE session_cardio.session_id = excluded.session_id;";
        _ = command.Parameters.AddWithValue("$id", ToText(activity.Id));
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        _ = command.Parameters.AddWithValue("$type", StoredCardio.ToText(cardio.Type));
        _ = command.Parameters.AddWithValue("$distance", StoredCardio.DistanceValue(cardio));
        _ = command.Parameters.AddWithValue("$resistance", StoredCardio.ResistanceValue(cardio));
        _ = command.Parameters.AddWithValue("$started", activity.CardioPeriod is { } period ? ToText(period.Start) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$stopped", activity.CardioPeriod is { End: { } end } ? ToText(end) : DBNull.Value);
        RequireOneRow(command);
    }

    /// <summary>Reads the own period of a cardio row: the start in column 5 and the stop in column 6.</summary>
    /// <param name="reader">The reader on the cardio row.</param>
    /// <returns>The period, or null when the cardio activity has not started.</returns>
    private static ActivePeriod? ReadCardioPeriod(SqliteDataReader reader)
    {
        return reader.IsDBNull(5)
            ? null
            : new ActivePeriod(ToInstant(reader.GetString(5)), reader.IsDBNull(6) ? null : ToInstant(reader.GetString(6)));
    }
}
