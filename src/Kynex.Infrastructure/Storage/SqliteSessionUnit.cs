using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes workout sessions inside one SQLite transaction.</summary>
/// <param name="connection">The open connection.</param>
/// <param name="transaction">The transaction of the unit.</param>
internal sealed partial class SqliteSessionUnit(SqliteConnection connection, SqliteTransaction transaction) : IWorkoutSessionUnit
{
    private const string INSTANT_FORMAT = "O";

    public WorkoutSession? Find(Guid sessionId)
    {
        string id = ToText(sessionId);
        using SqliteCommand command = CreateCommand();
        command.CommandText = "SELECT state FROM workout_session WHERE id = $id;";
        _ = command.Parameters.AddWithValue("$id", id);
        return command.ExecuteScalar() is string state
            ? WorkoutSession.Restore(sessionId, ToState(state), ReadActivePeriods(id), ReadActivities(id))
            : null;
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
        _ = command.Parameters.AddWithValue("$id", ToText(exerciseId));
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
        _ = command.Parameters.AddWithValue("$id", ToText(exercise.Id));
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
            MarkFavorite(ToText(exerciseId));
        }
        else
        {
            UnmarkFavorite(ToText(exerciseId));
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
        string sessionId = ToText(session.Id);
        using (SqliteCommand command = CreateCommand())
        {
            command.CommandText =
                "INSERT INTO workout_session (id, state) VALUES ($id, $state) "
                + "ON CONFLICT (id) DO UPDATE SET state = excluded.state;";
            _ = command.Parameters.AddWithValue("$id", sessionId);
            _ = command.Parameters.AddWithValue("$state", ToText(session.State));
            _ = command.ExecuteNonQuery();
        }

        for (int ordinal = 0; ordinal < session.ActivePeriods.Count; ordinal++)
        {
            SavePeriod(sessionId, ordinal, session.ActivePeriods[ordinal]);
        }

        string keptActivityIds = ToJson(session.Activities.Select(static activity => activity.Id));
        DeleteRemovedSessionTargets(sessionId, keptActivityIds);
        DeleteRemovedSets(sessionId, ToJson(session.Activities.SelectMany(static activity => activity.Sets).Select(static set => set.Id)));
        DeleteRemovedActivities(sessionId, keptActivityIds);
        DeleteRemovedCardio(sessionId, keptActivityIds);
        ParkSetOrdinals(sessionId);
        ParkActivityOrdinals(sessionId);
        ParkCardioOrdinals(sessionId);
        for (int ordinal = 0; ordinal < session.Activities.Count; ordinal++)
        {
            SessionActivity activity = session.Activities[ordinal];
            if (activity.IsCardio)
            {
                SaveCardio(sessionId, ordinal, activity.Id, activity.Cardio);
                continue;
            }

            SaveActivity(sessionId, ordinal, activity, activity.Exercise);
            for (int setOrdinal = 0; setOrdinal < activity.Sets.Count; setOrdinal++)
            {
                SaveSet(ToText(activity.Id), setOrdinal, activity.Sets[setOrdinal]);
            }

            for (int targetOrdinal = 0; targetOrdinal < activity.Targets.Count; targetOrdinal++)
            {
                SaveSessionTarget(ToText(activity.Id), targetOrdinal, activity.Targets[targetOrdinal]);
            }
        }
    }

    private static string ToText(Guid id)
    {
        return id.ToString("D", CultureInfo.InvariantCulture);
    }

    /// <summary>Writes identifiers as a JSON array of strings, for the SQLite function json_each.</summary>
    /// <param name="ids">The identifiers.</param>
    /// <returns>The JSON array.</returns>
    /// <remarks>The writer needs no reflection, so the trimmed Android app can run it.</remarks>
    private static string ToJson(IEnumerable<Guid> ids)
    {
        ArrayBufferWriter<byte> buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartArray();
            foreach (Guid id in ids)
            {
                writer.WriteStringValue(ToText(id));
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static string ToText(DateTimeOffset instant)
    {
        return instant.ToUniversalTime().ToString(INSTANT_FORMAT, CultureInfo.InvariantCulture);
    }

    private static DateTimeOffset ToInstant(string text)
    {
        return DateTimeOffset.ParseExact(text, INSTANT_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None);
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

    /// <summary>Reads the exercise snapshot of an activity row: the name in column 1, the form in column 2, the exercise identifier in column 3 and the built-in key in column 4.</summary>
    /// <param name="reader">The reader on the activity row.</param>
    /// <returns>The snapshot.</returns>
    /// <exception cref="InvalidDataException">The row has no exercise name or an unknown form.</exception>
    private static ExerciseSnapshot ReadSnapshot(SqliteDataReader reader)
    {
        string exerciseName = reader.GetString(1);
        return string.IsNullOrWhiteSpace(exerciseName)
            ? throw new InvalidDataException("The store has an activity without an exercise name.")
            : new ExerciseSnapshot(
                reader.IsDBNull(3) ? null : Guid.Parse(reader.GetString(3)),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                exerciseName,
                StoredForm.ToForm(reader.GetString(2)));
    }

    /// <summary>Reads the measurement of a set row. The row has the form in column 2 and the values in columns 3 to 5.</summary>
    /// <param name="reader">The reader on the set row.</param>
    /// <returns>The measurement.</returns>
    /// <exception cref="InvalidDataException">A value is not valid, or the values do not match the form.</exception>
    private static SetMeasurement ReadMeasurement(SqliteDataReader reader)
    {
        MeasurementForm form = StoredForm.ToForm(reader.GetString(2));
        Weight? weight = null;
        Repetitions? repetitions = null;
        Duration? duration = null;
        bool valid =
            (reader.IsDBNull(3)
                || Weight.TryFromKilograms(decimal.Parse(reader.GetString(3), NumberStyles.Number, CultureInfo.InvariantCulture), out weight))
            && (reader.IsDBNull(4) || Repetitions.TryFromCount(reader.GetInt32(4), out repetitions))
            && (reader.IsDBNull(5) || Duration.TryFromSeconds(reader.GetInt32(5), out duration));
        return valid && SetMeasurement.TryCreate(form, weight, repetitions, duration, out SetMeasurement? measurement)
            ? measurement
            : throw new InvalidDataException("The store has a set whose values do not match its measurement form.");
    }

    /// <summary>Adds the values of a measurement as the parameters $weight, $repetitions and $duration. An absent value is null.</summary>
    /// <param name="command">The command.</param>
    /// <param name="measurement">The measurement.</param>
    private static void AddMeasurement(SqliteCommand command, SetMeasurement measurement)
    {
        _ = command.Parameters.AddWithValue(
            "$weight",
            measurement.Weight is { } weight ? weight.Kilograms.ToString(CultureInfo.InvariantCulture) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$repetitions", measurement.Repetitions is { } repetitions ? repetitions.Count : DBNull.Value);
        _ = command.Parameters.AddWithValue("$duration", measurement.Duration is { } duration ? duration.Seconds : DBNull.Value);
    }

    /// <summary>
    /// Runs an upsert that updates only a row of the same owner. No changed row means that another
    /// session or activity owns the identifier. That is a constraint failure, so the transaction rolls back.
    /// </summary>
    /// <param name="command">The upsert command.</param>
    /// <exception cref="SqliteException">Another session or activity owns the identifier.</exception>
    private static void RequireOneRow(SqliteCommand command)
    {
        if (command.ExecuteNonQuery() != 1)
        {
            throw new SqliteException("Another session or activity owns the identifier.", raw.SQLITE_CONSTRAINT);
        }
    }

    private SqliteCommand CreateCommand()
    {
        SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        return command;
    }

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
            DateTimeOffset? end = reader.IsDBNull(1) ? null : ToInstant(reader.GetString(1));
            periods.Add(new ActivePeriod(ToInstant(reader.GetString(0)), end));
        }

        return periods;
    }

    private List<SessionActivity> ReadActivities(string sessionId)
    {
        Dictionary<string, List<WorkingSet>> sets = ReadSets(sessionId);
        Dictionary<string, List<SetMeasurement>> targets = ReadSessionTargets(sessionId);
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT id, exercise_name, measurement_form, exercise_id, builtin_key, ordinal FROM session_activity "
            + "WHERE session_id = $id ORDER BY ordinal;";
        _ = command.Parameters.AddWithValue("$id", sessionId);
        using SqliteDataReader reader = command.ExecuteReader();
        List<(long Ordinal, SessionActivity Activity)> activities = ReadCardioActivities(sessionId);
        while (reader.Read())
        {
            string id = reader.GetString(0);
            ExerciseSnapshot exercise = ReadSnapshot(reader);
            activities.Add((reader.GetInt64(5), new SessionActivity(Guid.Parse(id), exercise, sets.GetValueOrDefault(id, []), targets.GetValueOrDefault(id, []))));
        }

        return [.. activities.OrderBy(static item => item.Ordinal).Select(static item => item.Activity)];
    }

    private Dictionary<string, List<WorkingSet>> ReadSets(string sessionId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT s.activity_id, s.id, a.measurement_form, s.weight_kilograms, s.repetitions, s.duration_seconds, s.completed_utc "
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
                ReadMeasurement(reader),
                ToInstant(reader.GetString(6))));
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
        _ = command.Parameters.AddWithValue("$started", ToText(period.Start));
        _ = command.Parameters.AddWithValue("$ended", period.End is { } end ? ToText(end) : DBNull.Value);
        _ = command.ExecuteNonQuery();
    }

    private void SaveActivity(string sessionId, int ordinal, SessionActivity activity, ExerciseSnapshot exercise)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "INSERT INTO session_activity (id, session_id, ordinal, exercise_name, measurement_form, exercise_id, builtin_key) "
            + "VALUES ($id, $session, $ordinal, $name, $form, $exercise, $key) "
            + "ON CONFLICT (id) DO UPDATE SET ordinal = excluded.ordinal, exercise_name = excluded.exercise_name, "
            + "measurement_form = excluded.measurement_form, exercise_id = excluded.exercise_id, builtin_key = excluded.builtin_key "
            + "WHERE session_activity.session_id = excluded.session_id;";
        _ = command.Parameters.AddWithValue("$id", ToText(activity.Id));
        _ = command.Parameters.AddWithValue("$session", sessionId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        _ = command.Parameters.AddWithValue("$name", exercise.Name);
        _ = command.Parameters.AddWithValue("$form", StoredForm.ToText(exercise.Form));
        _ = command.Parameters.AddWithValue("$exercise", exercise.ExerciseId is { } exerciseId ? ToText(exerciseId) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$key", exercise.BuiltInKey is { } key ? key : DBNull.Value);
        RequireOneRow(command);
    }

    private void SaveSet(string activityId, int ordinal, WorkingSet set)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, duration_seconds, completed_utc) "
            + "VALUES ($id, $activity, $ordinal, $weight, $repetitions, $duration, $completed) "
            + "ON CONFLICT (id) DO UPDATE SET "
            + "ordinal = excluded.ordinal, "
            + "weight_kilograms = excluded.weight_kilograms, "
            + "repetitions = excluded.repetitions, "
            + "duration_seconds = excluded.duration_seconds, "
            + "completed_utc = excluded.completed_utc "
            + "WHERE working_set.activity_id = excluded.activity_id;";
        _ = command.Parameters.AddWithValue("$id", ToText(set.Id));
        _ = command.Parameters.AddWithValue("$activity", activityId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        AddMeasurement(command, set.Measurement);
        _ = command.Parameters.AddWithValue("$completed", ToText(set.CompletedAt));
        RequireOneRow(command);
    }
}
