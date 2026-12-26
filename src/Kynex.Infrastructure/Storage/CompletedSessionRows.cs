using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// Reads the completed sessions for History in the transaction of a session unit: the History summaries with
/// three statements for all sessions.
/// </summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class CompletedSessionRows(Func<SqliteCommand> createCommand)
{
    /// <summary>Reads the summary of each completed session, in the order of the full list: the newest start first, then by identifier.</summary>
    /// <returns>The summaries.</returns>
    /// <remarks>
    /// Each statement walks one index in its own order, and the sort by start is in memory. A subquery for each session, or
    /// a sort in SQLite, made this read a large part of the time to open a long History.
    /// </remarks>
    public IReadOnlyList<WorkoutSummary> ListCompleted()
    {
        Dictionary<string, int> sets = ReadSetCounts();
        Dictionary<string, List<SummaryActivity>> activities = ReadCompletedActivities();
        List<(string Id, WorkoutSummary Summary)> summaries = [];
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT p.session_id, s.utc_offset_minutes, p.started_utc, p.ended_utc FROM session_active_period AS p "
            + "JOIN workout_session AS s ON s.id = p.session_id WHERE s.state = 'completed' ORDER BY p.session_id, p.ordinal;";
        using SqliteDataReader reader = command.ExecuteReader();
        string? current = null;
        TimeSpan? offset = null;
        List<ActivePeriod> periods = [];
        while (reader.Read())
        {
            string id = reader.GetString(0);
            if (!string.Equals(id, current, StringComparison.Ordinal))
            {
                AddSummary(summaries, current, offset, periods, sets, activities);
                current = id;
                offset = reader.IsDBNull(1) ? null : TimeSpan.FromMinutes(reader.GetInt64(1));
                periods.Clear();
            }

            DateTimeOffset? end = reader.IsDBNull(3) ? null : StoredValue.ToInstant(reader.GetString(3));
            periods.Add(new ActivePeriod(StoredValue.ToInstant(reader.GetString(2)), end));
        }

        AddSummary(summaries, current, offset, periods, sets, activities);
        summaries.Sort(static (left, right) => right.Summary.StartedAt.CompareTo(left.Summary.StartedAt) is var order and not 0
            ? order
            : string.CompareOrdinal(left.Id, right.Id));
        return [.. summaries.Select(static entry => entry.Summary)];
    }

    private static void AddSummary(List<(string Id, WorkoutSummary Summary)> summaries, string? id, TimeSpan? offset, List<ActivePeriod> periods, Dictionary<string, int> sets, Dictionary<string, List<SummaryActivity>> activities)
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

        List<SummaryActivity> own = activities.GetValueOrDefault(id) ?? [];
        summaries.Add((id, new WorkoutSummary(Guid.Parse(id), periods[0].Start, end, active, offset, own.Count, sets.GetValueOrDefault(id), own)));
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

    /// <summary>Counts the sets of each session, warm-up sets included. A session with no set has no entry.</summary>
    /// <returns>The number of sets by session.</returns>
    private Dictionary<string, int> ReadSetCounts()
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT a.session_id, count(*) FROM session_activity AS a JOIN working_set AS w ON w.activity_id = a.id GROUP BY a.session_id;";
        using SqliteDataReader reader = command.ExecuteReader();
        Dictionary<string, int> sets = [with(StringComparer.Ordinal)];
        while (reader.Read())
        {
            sets[reader.GetString(0)] = reader.GetInt32(1);
        }

        return sets;
    }
}
