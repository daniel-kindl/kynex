using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Kynex.Core.Schedule;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes the weekly schedule in the transaction of a session unit.</summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class ScheduleRows(Func<SqliteCommand> createCommand)
{
    private const string DATE_FORMAT = "yyyy-MM-dd";

    public WeeklySchedule Read()
    {
        return WeeklySchedule.Restore(ReadEnabled(), ReadAssignments(), ReadSkips());
    }

    public void Save(WeeklySchedule schedule)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        SaveEnabled(schedule.RemindersEnabled);
        DeleteRemovedAssignments(StoredValue.ToJson(schedule.Assignments.Select(static assignment => assignment.Id)));
        foreach (ScheduleAssignment assignment in schedule.Assignments)
        {
            SaveAssignment(assignment);
        }

        DeleteSkips();
        foreach (SkippedOccurrence skip in schedule.Skips)
        {
            SaveSkip(skip);
        }
    }

    public IReadOnlyList<DateTimeOffset> ListCompletedStarts(DateTimeOffset since)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT min(p.started_utc) AS started_utc FROM workout_session AS s "
            + "JOIN session_active_period AS p ON p.session_id = s.id "
            + "WHERE s.state = 'completed' GROUP BY s.id HAVING min(p.started_utc) >= $since ORDER BY started_utc;";
        _ = command.Parameters.AddWithValue("$since", StoredValue.ToText(since));
        using SqliteDataReader reader = command.ExecuteReader();
        List<DateTimeOffset> starts = [];
        while (reader.Read())
        {
            starts.Add(StoredValue.ToInstant(reader.GetString(0)));
        }

        return starts;
    }

    private bool ReadEnabled()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT reminders_enabled FROM schedule_setting WHERE id = 1;";
        return command.ExecuteScalar() is long enabled && enabled == 1;
    }

    private List<ScheduleAssignment> ReadAssignments()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT id, routine_id, weekday, reminder_minutes FROM schedule_assignment ORDER BY rowid;";
        using SqliteDataReader reader = command.ExecuteReader();
        List<ScheduleAssignment> assignments = [];
        while (reader.Read())
        {
            assignments.Add(new ScheduleAssignment(
                Guid.Parse(reader.GetString(0)),
                Guid.Parse(reader.GetString(1)),
                (DayOfWeek)reader.GetInt32(2),
                reader.IsDBNull(3) ? null : TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(reader.GetInt32(3)))));
        }

        return assignments;
    }

    private List<SkippedOccurrence> ReadSkips()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT assignment_id, occurrence_date FROM schedule_skip;";
        using SqliteDataReader reader = command.ExecuteReader();
        List<SkippedOccurrence> skips = [];
        while (reader.Read())
        {
            skips.Add(new SkippedOccurrence(
                Guid.Parse(reader.GetString(0)),
                DateOnly.ParseExact(reader.GetString(1), DATE_FORMAT, CultureInfo.InvariantCulture)));
        }

        return skips;
    }

    private void SaveEnabled(bool enabled)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO schedule_setting (id, reminders_enabled) VALUES (1, $enabled) "
            + "ON CONFLICT (id) DO UPDATE SET reminders_enabled = excluded.reminders_enabled;";
        _ = command.Parameters.AddWithValue("$enabled", enabled ? 1 : 0);
        _ = command.ExecuteNonQuery();
    }

    private void DeleteRemovedAssignments(string keptIds)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM schedule_assignment WHERE id NOT IN (SELECT value FROM json_each($kept));";
        _ = command.Parameters.AddWithValue("$kept", keptIds);
        _ = command.ExecuteNonQuery();
    }

    private void SaveAssignment(ScheduleAssignment assignment)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO schedule_assignment (id, routine_id, weekday, reminder_minutes) VALUES ($id, $routine, $weekday, $minutes) "
            + "ON CONFLICT (id) DO UPDATE SET routine_id = excluded.routine_id, weekday = excluded.weekday, "
            + "reminder_minutes = excluded.reminder_minutes;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(assignment.Id));
        _ = command.Parameters.AddWithValue("$routine", StoredValue.ToText(assignment.RoutineId));
        _ = command.Parameters.AddWithValue("$weekday", (int)assignment.Day);
        _ = command.Parameters.AddWithValue("$minutes", assignment.ReminderTime is { } time ? (int)time.ToTimeSpan().TotalMinutes : DBNull.Value);
        _ = command.ExecuteNonQuery();
    }

    private void DeleteSkips()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM schedule_skip;";
        _ = command.ExecuteNonQuery();
    }

    private void SaveSkip(SkippedOccurrence skip)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "INSERT INTO schedule_skip (assignment_id, occurrence_date) VALUES ($assignment, $date);";
        _ = command.Parameters.AddWithValue("$assignment", StoredValue.ToText(skip.AssignmentId));
        _ = command.Parameters.AddWithValue("$date", skip.Date.ToString(DATE_FORMAT, CultureInfo.InvariantCulture));
        _ = command.ExecuteNonQuery();
    }
}
