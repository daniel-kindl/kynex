using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes workout sessions inside one SQLite transaction.</summary>
/// <param name="connection">The open connection.</param>
/// <param name="transaction">The transaction of the unit.</param>
internal sealed partial class SqliteSessionUnit(SqliteConnection connection, SqliteTransaction transaction)
    : SqliteZoneUnit(connection, transaction), IWorkoutSessionUnit
{
    public WorkoutSession? Find(Guid sessionId)
    {
        string id = StoredValue.ToText(sessionId);
        WorkoutSessionState state;
        SessionMetadata metadata;
        using (SqliteCommand command = CreateCommand())
        {
            command.CommandText = "SELECT state, revision, notes, utc_offset_minutes FROM workout_session WHERE id = $id;";
            _ = command.Parameters.AddWithValue("$id", id);
            using SqliteDataReader reader = command.ExecuteReader();
            if (!reader.Read())
            {
                return null;
            }

            state = ToState(reader.GetString(0));
            metadata = new SessionMetadata(
                reader.GetInt64(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : TimeSpan.FromMinutes(reader.GetInt64(3)));
        }

        return WorkoutSession.Restore(sessionId, state, ReadActivePeriods(id), ReadActivities(id), Rests.Read(id), metadata);
    }

    public Routine? FindRoutine(Guid routineId)
    {
        return Routines.Find(routineId);
    }

    public IReadOnlyList<Routine> ListRoutines()
    {
        return Routines.List();
    }

    public IReadOnlyList<WorkoutSession> ListCompleted()
    {
        List<Guid> ids = [];
        using (SqliteCommand command = CreateCommand())
        {
            command.CommandText =
                "SELECT s.id FROM workout_session AS s WHERE s.state = 'completed' "
                + "ORDER BY (SELECT min(p.started_utc) FROM session_active_period AS p WHERE p.session_id = s.id) DESC, s.id;";
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                ids.Add(Guid.Parse(reader.GetString(0)));
            }
        }

        return [.. ids.Select(id => Find(id)!)];
    }

    public IReadOnlyList<WorkoutSummary> ListCompletedSummaries()
    {
        return Completed.ListCompleted();
    }

    public IReadOnlyList<WorkoutSession> ListCompletedSince(DateTimeOffset since)
    {
        return [.. Completed.ListIdsSince(since).Select(id => Find(id)!)];
    }

    public IReadOnlyList<WorkoutSession> ListCompletedWith(ExerciseSnapshot exercise)
    {
        return [.. Completed.ListIdsWith(exercise).Select(id => Find(id)!)];
    }

    public WorkoutSession? FindNewestCompleted()
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT s.id FROM workout_session AS s WHERE s.state = 'completed' "
            + "ORDER BY (SELECT min(p.started_utc) FROM session_active_period AS p WHERE p.session_id = s.id) DESC, s.id LIMIT 1;";
        return command.ExecuteScalar() is string id ? Find(Guid.Parse(id)) : null;
    }

    public void SaveRoutine(Routine routine)
    {
        Routines.Save(routine);
    }

    public void DeleteRoutine(Guid routineId)
    {
        Routines.Delete(routineId);
    }

    public TimeSpan? FindExerciseRest(Guid exerciseId)
    {
        return Rests.FindExercise(exerciseId);
    }

    public void SaveExerciseRest(Guid exerciseId, TimeSpan? rest)
    {
        Rests.SaveExercise(exerciseId, rest);
    }

    public TimeSpan? FindGlobalRest()
    {
        return Rests.FindGlobal();
    }

    public void SaveGlobalRest(TimeSpan rest)
    {
        Rests.SaveGlobal(rest);
    }

    public void AppendHeartRate(Guid sessionId, HeartRateEntry entry)
    {
        HeartRates.Append(StoredValue.ToText(sessionId), entry);
    }

    public IReadOnlyList<HeartRateEntry> ReadHeartRate(Guid sessionId)
    {
        return HeartRates.Read(StoredValue.ToText(sessionId));
    }

    public HeartRateEntry? FindLastHeartRate(Guid sessionId)
    {
        return HeartRates.FindLast(StoredValue.ToText(sessionId));
    }

    public HeartRateSensor? FindPreferredSensor()
    {
        return HeartRates.FindPreferred();
    }

    public void SavePreferredSensor(HeartRateSensor sensor)
    {
        HeartRates.SavePreferred(sensor);
    }

    public void ForgetPreferredSensor()
    {
        HeartRates.ForgetPreferred();
    }

    public DisplayUnits? FindDisplayUnits()
    {
        return DisplaySettingRows.Find(CreateCommand);
    }

    public void SaveDisplayUnits(DisplayUnits units)
    {
        DisplaySettingRows.Save(CreateCommand, units);
    }

    public WorkoutSession? FindOpen()
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText = "SELECT id FROM workout_session WHERE state IN ('active', 'paused');";
        return command.ExecuteScalar() is string id ? Find(Guid.Parse(id)) : null;
    }

    public ExerciseDefinition? FindCustomExercise(Guid exerciseId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText = "SELECT id, name, measurement_form, archived FROM custom_exercise WHERE id = $id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(exerciseId));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read() ? ReadCustomExercise(reader) : null;
    }

    public void SaveCustomExercise(ExerciseDefinition exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "INSERT INTO custom_exercise (id, name, measurement_form, archived) VALUES ($id, $name, $form, $archived) "
            + "ON CONFLICT (id) DO UPDATE SET name = excluded.name, measurement_form = excluded.measurement_form, archived = excluded.archived;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(exercise.Id));
        _ = command.Parameters.AddWithValue("$name", exercise.Name);
        _ = command.Parameters.AddWithValue("$form", StoredForm.ToText(exercise.Form));
        _ = command.Parameters.AddWithValue("$archived", exercise.IsArchived ? 1 : 0);
        _ = command.ExecuteNonQuery();
    }

    public IReadOnlyList<ExerciseDefinition> ReadCustomExercises()
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText = "SELECT id, name, measurement_form, archived FROM custom_exercise;";
        using SqliteDataReader reader = command.ExecuteReader();
        List<ExerciseDefinition> exercises = [];
        while (reader.Read())
        {
            exercises.Add(ReadCustomExercise(reader));
        }

        return exercises;
    }

    public IReadOnlySet<Guid> ReadFavoriteExerciseIds()
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText = "SELECT exercise_id FROM favorite_exercise;";
        using SqliteDataReader reader = command.ExecuteReader();
        HashSet<Guid> ids = [];
        while (reader.Read())
        {
            _ = ids.Add(Guid.Parse(reader.GetString(0)));
        }

        return ids;
    }

    public void SetFavorite(Guid exerciseId, bool isFavorite)
    {
        if (isFavorite)
        {
            MarkFavorite(StoredValue.ToText(exerciseId));
        }
        else
        {
            UnmarkFavorite(StoredValue.ToText(exerciseId));
        }
    }

    public IReadOnlyList<Guid> ReadRecentExerciseIds()
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT a.exercise_id FROM session_activity AS a "
            + "JOIN workout_session AS s ON s.id = a.session_id "
            + "JOIN session_active_period AS p ON p.session_id = s.id AND p.ordinal = 0 "
            + "WHERE a.exercise_id IS NOT NULL AND s.state <> 'discarded' "
            + "ORDER BY p.started_utc DESC, s.id DESC, a.ordinal DESC;";
        using SqliteDataReader reader = command.ExecuteReader();
        List<Guid> ids = [];
        HashSet<Guid> seen = [];
        while (reader.Read())
        {
            Guid id = Guid.Parse(reader.GetString(0));
            if (seen.Add(id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    public void Save(WorkoutSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        string sessionId = StoredValue.ToText(session.Id);
        using (SqliteCommand command = CreateCommand())
        {
            command.CommandText =
                "INSERT INTO workout_session (id, state, revision, notes, utc_offset_minutes) VALUES ($id, $state, $revision, $notes, $offset) "
                + "ON CONFLICT (id) DO UPDATE SET state = excluded.state, revision = excluded.revision, notes = excluded.notes, "
                + "utc_offset_minutes = excluded.utc_offset_minutes;";
            _ = command.Parameters.AddWithValue("$id", sessionId);
            _ = command.Parameters.AddWithValue("$state", ToText(session.State));
            _ = command.Parameters.AddWithValue("$revision", session.Revision);
            _ = command.Parameters.AddWithValue("$notes", session.Notes is { } notes ? notes : DBNull.Value);
            _ = command.Parameters.AddWithValue("$offset", session.UtcOffset is { } offset ? (long)offset.TotalMinutes : DBNull.Value);
            _ = command.ExecuteNonQuery();
        }

        for (int ordinal = 0; ordinal < session.ActivePeriods.Count; ordinal++)
        {
            SavePeriod(sessionId, ordinal, session.ActivePeriods[ordinal]);
        }

        Rests.Delete(sessionId);
        string keptActivityIds = StoredValue.ToJson(session.Activities.Select(static activity => activity.Id));
        DeleteRemovedSessionTargets(sessionId, keptActivityIds);
        DeleteRemovedSets(sessionId, StoredValue.ToJson(session.Activities.SelectMany(static activity => activity.Sets).Select(static set => set.Id)));
        DeleteRemovedActivities(sessionId, keptActivityIds);
        Cardio.DeleteRemoved(sessionId, keptActivityIds);
        ParkSetOrdinals(sessionId);
        ParkActivityOrdinals(sessionId);
        Cardio.ParkOrdinals(sessionId);
        for (int ordinal = 0; ordinal < session.Activities.Count; ordinal++)
        {
            SessionActivity activity = session.Activities[ordinal];
            if (activity.IsCardio)
            {
                Cardio.Save(sessionId, ordinal, activity.Id, activity.Cardio, activity.CardioPeriod);
                continue;
            }

            SaveActivity(sessionId, ordinal, activity, activity.Exercise);
            for (int setOrdinal = 0; setOrdinal < activity.Sets.Count; setOrdinal++)
            {
                SaveSet(StoredValue.ToText(activity.Id), setOrdinal, activity.Sets[setOrdinal]);
            }

            for (int targetOrdinal = 0; targetOrdinal < activity.Targets.Count; targetOrdinal++)
            {
                SaveSessionTarget(StoredValue.ToText(activity.Id), targetOrdinal, activity.Targets[targetOrdinal]);
            }
        }

        if (session.Rest is { } rest)
        {
            Rests.Save(sessionId, rest);
        }
    }

    private static string ToText(WorkoutSessionState state)
    {
        return state switch
        {
            WorkoutSessionState.Draft => "draft",
            WorkoutSessionState.Active => "active",
            WorkoutSessionState.Paused => "paused",
            WorkoutSessionState.Completed => "completed",
            WorkoutSessionState.Discarded => "discarded",
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, message: null),
        };
    }

    private static WorkoutSessionState ToState(string text)
    {
        return text switch
        {
            "draft" => WorkoutSessionState.Draft,
            "active" => WorkoutSessionState.Active,
            "paused" => WorkoutSessionState.Paused,
            "completed" => WorkoutSessionState.Completed,
            "discarded" => WorkoutSessionState.Discarded,
            _ => throw new InvalidDataException("The store has a session state that this build does not know."),
        };
    }

    /// <summary>Reads a custom exercise row: identifier, name, form and archive flag.</summary>
    /// <param name="reader">The reader on the row.</param>
    /// <returns>The custom exercise.</returns>
    /// <exception cref="InvalidDataException">The row has no name or an unknown form.</exception>
    private static ExerciseDefinition ReadCustomExercise(SqliteDataReader reader)
    {
        string name = reader.GetString(1);
        return string.IsNullOrWhiteSpace(name)
            ? throw new InvalidDataException("The store has a custom exercise without a name.")
            : new ExerciseDefinition(Guid.Parse(reader.GetString(0)), name, StoredForm.ToForm(reader.GetString(2)), BuiltInKey: null, reader.GetInt64(3) == 1);
    }

    private SessionCardioRows Cardio => field ??= new(CreateCommand);

    private CompletedSessionRows Completed => field ??= new(CreateCommand);

    private SessionRestRows Rests => field ??= new(CreateCommand);

    private RoutineRows Routines => field ??= new(CreateCommand);

    private HeartRateRows HeartRates => field ??= new(CreateCommand);

    private List<ActivePeriod> ReadActivePeriods(string sessionId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT started_utc, ended_utc FROM session_active_period "
            + "WHERE session_id = $id ORDER BY ordinal;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        List<ActivePeriod> periods = [];
        while (reader.Read())
        {
            DateTimeOffset? end = reader.IsDBNull(1) ? null : StoredValue.ToInstant(reader.GetString(1));
            periods.Add(new ActivePeriod(StoredValue.ToInstant(reader.GetString(0)), end));
        }

        return periods;
    }

    private List<SessionActivity> ReadActivities(string sessionId)
    {
        Dictionary<string, List<WorkingSet>> sets = ReadSets(sessionId);
        Dictionary<string, List<SetMeasurement>> targets = ReadSessionTargets(sessionId);
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT id, exercise_name, measurement_form, exercise_id, builtin_key, ordinal, routine_rest_seconds FROM session_activity "
            + "WHERE session_id = $id ORDER BY ordinal;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        SortedDictionary<long, SessionActivity> activities = Cardio.Read(sessionId);
        while (reader.Read())
        {
            string id = reader.GetString(0);
            ExerciseSnapshot exercise = StoredMeasurement.ReadSnapshot(reader);
            SessionActivity activity = new(Guid.Parse(id), exercise, sets.GetValueOrDefault(id, []), targets.GetValueOrDefault(id, []), StoredRest.ReadOptional(reader, 6));
            if (!activities.TryAdd(reader.GetInt64(5), activity))
            {
                throw new InvalidDataException("The store has a strength activity and a cardio activity at the same place.");
            }
        }

        return [.. activities.Values];
    }

    private Dictionary<string, List<WorkingSet>> ReadSets(string sessionId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT s.activity_id, s.id, a.measurement_form, s.weight_kilograms, s.repetitions, s.duration_seconds, s.completed_utc, s.warmup "
            + "FROM working_set AS s JOIN session_activity AS a ON a.id = s.activity_id "
            + "WHERE a.session_id = $id ORDER BY a.ordinal, s.ordinal;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        Dictionary<string, List<WorkingSet>> sets = [with(StringComparer.Ordinal)];
        while (reader.Read())
        {
            string activityId = reader.GetString(0);
            if (!sets.TryGetValue(activityId, out List<WorkingSet>? activitySets))
            {
                activitySets = [];
                sets.Add(activityId, activitySets);
            }

            activitySets.Add(new WorkingSet(
                Guid.Parse(reader.GetString(1)),
                StoredMeasurement.ReadMeasurement(reader),
                StoredValue.ToInstant(reader.GetString(6)))
            {
                IsWarmup = reader.GetInt64(7) switch
                {
                    0 => false,
                    1 => true,
                    _ => throw new InvalidDataException("The store has a set with a warm-up value that is not 0 or 1."),
                },
            });
        }

        return sets;
    }

    private void MarkFavorite(string exerciseId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText = "INSERT INTO favorite_exercise (exercise_id) VALUES ($id) ON CONFLICT (exercise_id) DO NOTHING;";
        _ = command.Parameters.AddWithValue("$id", exerciseId);
        _ = command.ExecuteNonQuery();
    }

    private void UnmarkFavorite(string exerciseId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText = "DELETE FROM favorite_exercise WHERE exercise_id = $id;";
        _ = command.Parameters.AddWithValue("$id", exerciseId);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Deletes the stored sets of a session that the session no longer has.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="keptSetIds">The sets of the session, as a JSON array.</param>
    private void DeleteRemovedSets(string sessionId, string keptSetIds)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "DELETE FROM working_set "
            + "WHERE activity_id IN (SELECT id FROM session_activity WHERE session_id = $id) "
            + "AND id NOT IN (SELECT value FROM json_each($kept));";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.Parameters.AddWithValue("$kept", keptSetIds);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Deletes the stored activities of a session that the session no longer has. Their sets are already deleted.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="keptActivityIds">The activities of the session, as a JSON array.</param>
    private void DeleteRemovedActivities(string sessionId, string keptActivityIds)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "DELETE FROM session_activity "
            + "WHERE session_id = $id AND id NOT IN (SELECT value FROM json_each($kept));";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.Parameters.AddWithValue("$kept", keptActivityIds);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>
    /// Moves the stored positions of the activities of a session to negative values. A position is unique in a
    /// session, and SQLite checks that row by row. The save then writes each new position to a free value.
    /// Each stored activity and set of the session must be in the saved session, so that the save writes a
    /// non-negative position to each parked row. A save that leaves out a stored row must delete it first.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    private void ParkActivityOrdinals(string sessionId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText = "UPDATE session_activity SET ordinal = -1 - ordinal WHERE session_id = $id;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Moves the stored positions of the sets of a session to negative values, as <see cref="ParkActivityOrdinals"/> does.</summary>
    /// <param name="sessionId">The session.</param>
    private void ParkSetOrdinals(string sessionId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "UPDATE working_set SET ordinal = -1 - ordinal "
            + "WHERE activity_id IN (SELECT id FROM session_activity WHERE session_id = $id);";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        _ = command.ExecuteNonQuery();
    }

    private void SavePeriod(string sessionId, int ordinal, ActivePeriod period)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "INSERT INTO session_active_period (session_id, ordinal, started_utc, ended_utc) "
            + "VALUES ($session, $ordinal, $started, $ended) "
            + "ON CONFLICT (session_id, ordinal) DO UPDATE "
            + "SET started_utc = excluded.started_utc, ended_utc = excluded.ended_utc;";
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        _ = command.Parameters.AddWithValue("$started", StoredValue.ToText(period.Start));
        _ = command.Parameters.AddWithValue("$ended", period.End is { } end ? StoredValue.ToText(end) : DBNull.Value);
        _ = command.ExecuteNonQuery();
    }

    private void SaveActivity(string sessionId, int ordinal, SessionActivity activity, ExerciseSnapshot exercise)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "INSERT INTO session_activity (id, session_id, ordinal, exercise_name, measurement_form, exercise_id, builtin_key, routine_rest_seconds) "
            + "VALUES ($id, $session, $ordinal, $name, $form, $exercise, $key, $rest) "
            + "ON CONFLICT (id) DO UPDATE SET ordinal = excluded.ordinal, exercise_name = excluded.exercise_name, "
            + "measurement_form = excluded.measurement_form, exercise_id = excluded.exercise_id, builtin_key = excluded.builtin_key, "
            + "routine_rest_seconds = excluded.routine_rest_seconds "
            + "WHERE session_activity.session_id = excluded.session_id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(activity.Id));
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        _ = command.Parameters.AddWithValue("$name", exercise.Name);
        _ = command.Parameters.AddWithValue("$form", StoredForm.ToText(exercise.Form));
        _ = command.Parameters.AddWithValue("$exercise", exercise.ExerciseId is { } exerciseId ? StoredValue.ToText(exerciseId) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$key", exercise.BuiltInKey is { } key ? key : DBNull.Value);
        _ = command.Parameters.AddWithValue("$rest", StoredRest.ToColumn(activity.RoutineRest));
        StoredValue.RequireOneRow(command);
    }

    private void SaveSet(string activityId, int ordinal, WorkingSet set)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, duration_seconds, completed_utc, warmup) "
            + "VALUES ($id, $activity, $ordinal, $weight, $repetitions, $duration, $completed, $warmup) "
            + "ON CONFLICT (id) DO UPDATE SET "
            + "ordinal = excluded.ordinal, "
            + "weight_kilograms = excluded.weight_kilograms, "
            + "repetitions = excluded.repetitions, "
            + "duration_seconds = excluded.duration_seconds, "
            + "completed_utc = excluded.completed_utc, "
            + "warmup = excluded.warmup "
            + "WHERE working_set.activity_id = excluded.activity_id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(set.Id));
        _ = command.Parameters.AddWithValue("$activity", activityId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        StoredMeasurement.AddMeasurement(command, set.Measurement);
        _ = command.Parameters.AddWithValue("$completed", StoredValue.ToText(set.CompletedAt));
        _ = command.Parameters.AddWithValue("$warmup", set.IsWarmup ? 1 : 0);
        StoredValue.RequireOneRow(command);
    }
}
