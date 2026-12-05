using System;
using System.Collections.Generic;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// Reads and writes the cardio activities of a session in the transaction of a session unit. A cardio activity shares the
/// activity order with the strength activities.
/// </summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class SessionCardioRows(Func<SqliteCommand> createCommand)
{
    /// <summary>Reads the cardio activities of a session by ordinal. The strength activities share the same ordinals.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The cardio activities by ordinal.</returns>
    public SortedDictionary<long, SessionActivity> Read(string sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT id, ordinal, cardio_type, distance_metres, resistance_level, started_utc, stopped_utc, "
            + "average_heart_rate_bpm, peak_heart_rate_bpm FROM session_cardio "
            + "WHERE session_id = $id ORDER BY ordinal;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        SortedDictionary<long, SessionActivity> activities = [];
        while (reader.Read())
        {
            activities.Add(reader.GetInt64(1), new SessionActivity(Guid.Parse(reader.GetString(0)), StoredCardio.Read(reader), ReadCardioPeriod(reader)));
        }

        return activities;
    }

    /// <summary>Deletes the cardio activities that a session no longer has.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="keptActivityIds">The activities of the session, as a JSON array.</param>
    public void DeleteRemoved(string sessionId, string keptActivityIds)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "DELETE FROM session_cardio "
            + "WHERE session_id = $id AND id NOT IN (SELECT value FROM json_each($kept));";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.Parameters.AddWithValue("$kept", keptActivityIds);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Moves the ordinals of a session to negative values, so that the save can give new ordinals.</summary>
    /// <param name="sessionId">The session.</param>
    public void ParkOrdinals(string sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "UPDATE session_cardio SET ordinal = -1 - ordinal WHERE session_id = $id;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Inserts or updates the row of a cardio activity.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="ordinal">The place of the activity among all activities of the session.</param>
    /// <param name="activityId">The cardio activity.</param>
    /// <param name="cardio">The cardio values.</param>
    /// <param name="period">The start and the stop, or null when the activity has not started.</param>
    public void Save(string sessionId, int ordinal, Guid activityId, CardioEntry cardio, ActivePeriod? period)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO session_cardio (id, session_id, ordinal, cardio_type, distance_metres, resistance_level, "
            + "average_heart_rate_bpm, peak_heart_rate_bpm, started_utc, stopped_utc) "
            + "VALUES ($id, $session, $ordinal, $type, $distance, $resistance, $average, $peak, $started, $stopped) "
            + "ON CONFLICT (id) DO UPDATE SET ordinal = excluded.ordinal, cardio_type = excluded.cardio_type, "
            + "distance_metres = excluded.distance_metres, resistance_level = excluded.resistance_level, "
            + "average_heart_rate_bpm = excluded.average_heart_rate_bpm, peak_heart_rate_bpm = excluded.peak_heart_rate_bpm, "
            + "started_utc = excluded.started_utc, stopped_utc = excluded.stopped_utc "
            + "WHERE session_cardio.session_id = excluded.session_id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(activityId));
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        _ = command.Parameters.AddWithValue("$type", StoredCardio.ToText(cardio.Type));
        _ = command.Parameters.AddWithValue("$distance", StoredCardio.DistanceValue(cardio));
        _ = command.Parameters.AddWithValue("$resistance", StoredCardio.ResistanceValue(cardio));
        _ = command.Parameters.AddWithValue("$average", StoredCardio.HeartRateValue(cardio.AverageHeartRate));
        _ = command.Parameters.AddWithValue("$peak", StoredCardio.HeartRateValue(cardio.PeakHeartRate));
        _ = command.Parameters.AddWithValue("$started", period is { } started ? StoredValue.ToText(started.Start) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$stopped", period is { End: { } end } ? StoredValue.ToText(end) : DBNull.Value);
        StoredValue.RequireOneRow(command);
    }

    /// <summary>Reads the own period of a cardio row: the start in column 5 and the stop in column 6.</summary>
    /// <param name="reader">The reader on the cardio row.</param>
    /// <returns>The period, or null when the cardio activity has not started.</returns>
    private static ActivePeriod? ReadCardioPeriod(SqliteDataReader reader)
    {
        return reader.IsDBNull(5)
            ? null
            : new ActivePeriod(StoredValue.ToInstant(reader.GetString(5)), reader.IsDBNull(6) ? null : StoredValue.ToInstant(reader.GetString(6)));
    }
}
