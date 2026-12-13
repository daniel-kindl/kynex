using System;
using System.Collections.Generic;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// Reads the completed sessions for History and Progress in the transaction of a session unit (AC-039): the History
/// summaries with three statements for all sessions, and the identifiers of the sessions of a period or of an exercise,
/// so that Progress reads in full only the sessions that it shows.
/// </summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class CompletedSessionRows(Func<SqliteCommand> createCommand)
{
    /// <summary>Reads the identifiers of the completed sessions that start at or after an instant, the newest start first.</summary>
    /// <param name="since">The earliest start.</param>
    /// <returns>The identifiers.</returns>
    public IReadOnlyList<Guid> ListIdsSince(DateTimeOffset since)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT s.id FROM workout_session AS s JOIN session_active_period AS p ON p.session_id = s.id "
            + "WHERE s.state = 'completed' GROUP BY s.id HAVING min(p.started_utc) >= $since "
            + "ORDER BY min(p.started_utc) DESC, s.id;";
        _ = command.Parameters.AddWithValue("$since", StoredValue.ToText(since));
        return ReadIds(command);
    }

    /// <summary>Reads the summary of each completed session, in the order of the full list: the newest start first, then by identifier.</summary>
    /// <returns>The summaries.</returns>
    public IReadOnlyList<WorkoutSummary> ListCompleted()
    {
        Dictionary<string, (int Activities, int Sets)> sizes = ReadCompletedSizes();
        Dictionary<string, List<SummaryActivity>> activities = ReadCompletedActivities();
        List<WorkoutSummary> summaries = [];
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT s.id, s.utc_offset_minutes, p.started_utc, p.ended_utc FROM workout_session AS s "
            + "JOIN session_active_period AS p ON p.session_id = s.id WHERE s.state = 'completed' "
            + "ORDER BY (SELECT min(f.started_utc) FROM session_active_period AS f WHERE f.session_id = s.id) DESC, s.id, p.ordinal;";
        using SqliteDataReader reader = command.ExecuteReader();
        string? current = null;
        TimeSpan? offset = null;
        List<ActivePeriod> periods = [];
        while (reader.Read())
        {
            string id = reader.GetString(0);
            if (!string.Equals(id, current, StringComparison.Ordinal))
            {
                AddSummary(summaries, current, offset, periods, sizes, activities);
                current = id;
                offset = reader.IsDBNull(1) ? null : TimeSpan.FromMinutes(reader.GetInt64(1));
                periods.Clear();
            }

            DateTimeOffset? end = reader.IsDBNull(3) ? null : StoredValue.ToInstant(reader.GetString(3));
            periods.Add(new ActivePeriod(StoredValue.ToInstant(reader.GetString(2)), end));
        }

        AddSummary(summaries, current, offset, periods, sizes, activities);
        return summaries;
    }

    private static void AddSummary(List<WorkoutSummary> summaries, string? id, TimeSpan? offset, List<ActivePeriod> periods, Dictionary<string, (int Activities, int Sets)> sizes, Dictionary<string, List<SummaryActivity>> activities)
    {
        if (id is null)
        {
            return;
        }

        DateTimeOffset end = periods[^1].End ?? throw new System.IO.InvalidDataException("A completed session has an active period with no end.");
        TimeSpan active = TimeSpan.Zero;
        foreach (ActivePeriod period in periods)
        {
            active += (period.End ?? end) - period.Start;
        }

        (int count, int sets) = sizes.GetValueOrDefault(id);
        summaries.Add(new WorkoutSummary(Guid.Parse(id), periods[0].Start, end, active, offset, count, sets, activities.GetValueOrDefault(id) ?? []));
    }

    private static List<Guid> ReadIds(SqliteCommand command)
    {
        using SqliteDataReader reader = command.ExecuteReader();
        List<Guid> ids = [];
        while (reader.Read())
        {
            ids.Add(Guid.Parse(reader.GetString(0)));
        }

        return ids;
    }

    private Dictionary<string, List<SummaryActivity>> ReadCompletedActivities()
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT a.session_id, a.ordinal, a.exercise_name, NULL FROM session_activity AS a "
            + "JOIN workout_session AS s ON s.id = a.session_id WHERE s.state = 'completed' "
            + "UNION ALL SELECT c.session_id, c.ordinal, NULL, c.cardio_type FROM session_cardio AS c "
            + "JOIN workout_session AS s ON s.id = c.session_id WHERE s.state = 'completed' "
            + "ORDER BY 1, 2;";
        using SqliteDataReader reader = command.ExecuteReader();
        Dictionary<string, List<SummaryActivity>> activities = [with(StringComparer.Ordinal)];
        while (reader.Read())
        {
            string id = reader.GetString(0);
            if (!activities.TryGetValue(id, out List<SummaryActivity>? list))
            {
                list = [];
                activities[id] = list;
            }

            list.Add(reader.IsDBNull(3)
                ? new SummaryActivity(reader.GetString(2), CardioType: null)
                : new SummaryActivity(ExerciseName: null, StoredCardio.ToType(reader.GetString(3))));
        }

        return activities;
    }

    private Dictionary<string, (int Activities, int Sets)> ReadCompletedSizes()
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT s.id, "
            + "(SELECT count(*) FROM session_activity AS a WHERE a.session_id = s.id) "
            + "+ (SELECT count(*) FROM session_cardio AS c WHERE c.session_id = s.id), "
            + "(SELECT count(*) FROM working_set AS w JOIN session_activity AS a ON a.id = w.activity_id WHERE a.session_id = s.id) "
            + "FROM workout_session AS s WHERE s.state = 'completed';";
        using SqliteDataReader reader = command.ExecuteReader();
        Dictionary<string, (int Activities, int Sets)> sizes = [with(StringComparer.Ordinal)];
        while (reader.Read())
        {
            sizes[reader.GetString(0)] = (reader.GetInt32(1), reader.GetInt32(2));
        }

        return sizes;
    }
}
