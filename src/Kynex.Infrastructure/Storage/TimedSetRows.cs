using System;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// Reads and writes the lead-in before a timed set, the end mode of each exercise and the marker of a running timed set in the
/// transaction of a session unit.
/// </summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class TimedSetRows(Func<SqliteCommand> createCommand)
{
    private static readonly TimeSpan[] s_leadIns = [.. TrainingSettingsCommands.LeadInChoices];

    /// <summary>Reads the lead-in that the user set.</summary>
    /// <returns>The lead-in, or null when the user has not set one.</returns>
    public TimeSpan? FindLeadIn()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT lead_in_seconds FROM training_setting WHERE id = 1;";
        return command.ExecuteScalar() is long seconds && Array.Exists(s_leadIns, leadIn => (long)leadIn.TotalSeconds == seconds)
            ? TimeSpan.FromSeconds(seconds)
            : null;
    }

    /// <summary>Sets the lead-in. The rest default of the same row stays.</summary>
    /// <param name="leadIn">The lead-in.</param>
    public void SaveLeadIn(TimeSpan leadIn)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO training_setting (id, lead_in_seconds) VALUES (1, $seconds) "
            + "ON CONFLICT (id) DO UPDATE SET lead_in_seconds = excluded.lead_in_seconds;";
        _ = command.Parameters.AddWithValue("$seconds", (long)leadIn.TotalSeconds);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Reads the setting Timer alerts. A text that the store does not know reads as no setting.</summary>
    /// <returns>The setting, or null.</returns>
    public TimerAlertMode? FindTimerAlert()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT timer_alert FROM training_setting WHERE id = 1;";
        return command.ExecuteScalar() is string text ? TimerAlertNames.Parse(text) : null;
    }

    /// <summary>Writes the setting Timer alerts. The other training settings stay as they are.</summary>
    /// <param name="mode">The setting.</param>
    public void SaveTimerAlert(TimerAlertMode mode)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO training_setting (id, timer_alert) VALUES (1, $mode) "
            + "ON CONFLICT (id) DO UPDATE SET timer_alert = excluded.timer_alert;";
        _ = command.Parameters.AddWithValue("$mode", TimerAlertNames.Name(mode));
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Reads whether an exercise counts on past the target.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <returns>True when its flag is on.</returns>
    public bool FindOvertime(Guid exerciseId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT overtime FROM exercise_timer WHERE exercise_id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(exerciseId));
        return command.ExecuteScalar() is long overtime && overtime == 1;
    }

    /// <summary>Sets whether an exercise counts on past the target.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <param name="countsOn">True to count on.</param>
    public void SaveOvertime(Guid exerciseId, bool countsOn)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO exercise_timer (exercise_id, overtime) VALUES ($id, $overtime) "
            + "ON CONFLICT (exercise_id) DO UPDATE SET overtime = excluded.overtime;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(exerciseId));
        _ = command.Parameters.AddWithValue("$overtime", countsOn ? 1 : 0);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Reads the marker of a session.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The marker, or null when the session has none.</returns>
    public TimedSetMarker? FindMarker(Guid sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT activity_id, set_number FROM timed_set_marker WHERE session_id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(sessionId));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read() ? new TimedSetMarker(sessionId, Guid.Parse(reader.GetString(0)), (int)reader.GetInt64(1)) : null;
    }

    /// <summary>Sets the marker of a session.</summary>
    /// <param name="marker">The marker.</param>
    public void SaveMarker(TimedSetMarker marker)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO timed_set_marker (session_id, activity_id, set_number) VALUES ($session, $activity, $number) "
            + "ON CONFLICT (session_id) DO UPDATE SET activity_id = excluded.activity_id, set_number = excluded.set_number;";
        _ = command.Parameters.AddWithValue("$session", StoredValue.ToText(marker.SessionId));
        _ = command.Parameters.AddWithValue("$activity", StoredValue.ToText(marker.ActivityId));
        _ = command.Parameters.AddWithValue("$number", marker.SetNumber);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Removes the marker of a session.</summary>
    /// <param name="sessionId">The session.</param>
    public void DeleteMarker(Guid sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM timed_set_marker WHERE session_id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(sessionId));
        _ = command.ExecuteNonQuery();
    }
}
