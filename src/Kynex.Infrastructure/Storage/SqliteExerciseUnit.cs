using System;
using System.Collections.Generic;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// Reads the working sets of an exercise from the completed workouts inside one SQLite transaction: from the newest one
/// (R5) and from all of them (R11), counts the working sets of each activity, and lists the workouts of a cardio type. The session unit builds on it, as it builds on the timed set unit, so that the
/// session unit does not couple to these types.
/// </summary>
/// <param name="connection">The open connection.</param>
/// <param name="transaction">The transaction of the unit.</param>
internal abstract class SqliteExerciseUnit(SqliteConnection connection, SqliteTransaction transaction)
    : SqliteTimedSetUnit(connection, transaction)
{
    /// <summary>
    /// The condition that the activity a is the exercise that <see cref="AddExercise"/> gives. An activity with an identifier
    /// matches by the identifier or the built-in key. An activity from schema 1 has neither, so it matches by name and form.
    /// </summary>
    private const string SAME_EXERCISE =
        "a.measurement_form = $form "
        + "AND (a.exercise_id = $id OR (a.builtin_key IS NOT NULL AND a.builtin_key = $key) "
        + "OR (a.exercise_id IS NULL AND a.builtin_key IS NULL AND a.exercise_name = $name COLLATE NOCASE))";

    public IReadOnlyList<SetMeasurement> FindLastTimeSets(ExerciseSnapshot exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return FindLastTimeActivity(exercise) is { } activityId ? ReadWorkingMeasurements(activityId) : [];
    }

    public LastTimeSets? FindLastTime(ExerciseSnapshot exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return FindLastTimeActivity(exercise) is { } activityId ? new LastTimeSets(ReadSessionStart(activityId), ReadWorkingMeasurements(activityId)) : null;
    }

    public IReadOnlyList<ExerciseSet> ReadExerciseSets(ExerciseSnapshot exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT s.id, (SELECT min(p.started_utc) FROM session_active_period AS p WHERE p.session_id = s.id) AS started, "
            + "a.measurement_form, w.weight_kilograms, w.repetitions, w.duration_seconds, s.utc_offset_minutes "
            + "FROM session_activity AS a JOIN workout_session AS s ON s.id = a.session_id JOIN working_set AS w ON w.activity_id = a.id "
            + "WHERE s.state = 'completed' AND w.warmup = 0 AND " + SAME_EXERCISE + " "
            + "ORDER BY started, s.id, a.ordinal, w.ordinal;";
        AddExercise(command, exercise);
        using SqliteDataReader reader = command.ExecuteReader();
        List<ExerciseSet> sets = [];
        while (reader.Read())
        {
            sets.Add(new ExerciseSet(
                Guid.Parse(reader.GetString(0)),
                StoredValue.ToInstant(reader.GetString(1)),
                reader.IsDBNull(6) ? null : TimeSpan.FromMinutes(reader.GetInt64(6)),
                StoredMeasurement.ReadMeasurement(reader)));
        }

        return sets;
    }

    public IReadOnlyList<ActivitySetCount> ReadSetCounts()
    {
        // An activity from schema 1 has no identifier and no key, so it finds its built-in exercise by name and form.
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT (SELECT min(p.started_utc) FROM session_active_period AS p WHERE p.session_id = s.id) AS started, s.utc_offset_minutes, "
            + "coalesce(a.builtin_key, (SELECT b.builtin_key FROM builtin_exercise AS b WHERE b.exercise_id = a.exercise_id "
            + "OR (a.exercise_id IS NULL AND b.measurement_form = a.measurement_form AND b.name = a.exercise_name COLLATE NOCASE))), count(*) "
            + "FROM session_activity AS a JOIN workout_session AS s ON s.id = a.session_id JOIN working_set AS w ON w.activity_id = a.id "
            + "WHERE s.state = 'completed' AND w.warmup = 0 GROUP BY a.id ORDER BY started, s.id, a.ordinal;";
        using SqliteDataReader reader = command.ExecuteReader();
        List<ActivitySetCount> counts = [];
        while (reader.Read())
        {
            counts.Add(new ActivitySetCount(
                StoredValue.ToInstant(reader.GetString(0)),
                reader.IsDBNull(1) ? null : TimeSpan.FromMinutes(reader.GetInt64(1)),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetInt32(3)));
        }

        return counts;
    }

    public IReadOnlyList<Guid> ListCompletedWithCardio(CardioType type)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT s.id FROM workout_session AS s "
            + "WHERE s.state = 'completed' AND EXISTS (SELECT 1 FROM session_cardio AS c WHERE c.session_id = s.id AND c.cardio_type = $type) "
            + "ORDER BY (SELECT min(p.started_utc) FROM session_active_period AS p WHERE p.session_id = s.id), s.id;";
        _ = command.Parameters.AddWithValue("$type", StoredCardio.ToText(type));
        using SqliteDataReader reader = command.ExecuteReader();
        List<Guid> ids = [];
        while (reader.Read())
        {
            ids.Add(Guid.Parse(reader.GetString(0)));
        }

        return ids;
    }

    /// <summary>Reads the start of the session of an activity: the start of its first active period.</summary>
    /// <param name="activityId">The activity.</param>
    /// <returns>The start.</returns>
    private DateTimeOffset ReadSessionStart(string activityId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT min(p.started_utc) FROM session_active_period AS p JOIN session_activity AS a ON a.session_id = p.session_id "
            + "WHERE a.id = $activity;";
        _ = command.Parameters.AddWithValue("$activity", activityId);
        return StoredValue.ToInstant((string)command.ExecuteScalar()!);
    }

    /// <summary>
    /// Finds the activity of the exercise in the newest completed session that has a working set of it.
    /// </summary>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The identifier of the activity, or null.</returns>
    private string? FindLastTimeActivity(ExerciseSnapshot exercise)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT a.id FROM session_activity AS a JOIN workout_session AS s ON s.id = a.session_id "
            + "WHERE s.state = 'completed' AND " + SAME_EXERCISE + " "
            + "AND EXISTS (SELECT 1 FROM working_set AS w WHERE w.activity_id = a.id AND w.warmup = 0) "
            + "ORDER BY (SELECT min(p.started_utc) FROM session_active_period AS p WHERE p.session_id = s.id) DESC, s.id, a.ordinal LIMIT 1;";
        AddExercise(command, exercise);
        return command.ExecuteScalar() as string;
    }

    private static void AddExercise(SqliteCommand command, ExerciseSnapshot exercise)
    {
        _ = command.Parameters.AddWithValue("$form", StoredForm.ToText(exercise.Form));
        _ = command.Parameters.AddWithValue("$id", exercise.ExerciseId is { } id ? StoredValue.ToText(id) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$key", (object?)exercise.BuiltInKey ?? DBNull.Value);
        _ = command.Parameters.AddWithValue("$name", exercise.Name);
    }

    private List<SetMeasurement> ReadWorkingMeasurements(string activityId)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT s.activity_id, s.ordinal, a.measurement_form, s.weight_kilograms, s.repetitions, s.duration_seconds "
            + "FROM working_set AS s JOIN session_activity AS a ON a.id = s.activity_id "
            + "WHERE a.id = $activity AND s.warmup = 0 ORDER BY s.ordinal;";
        _ = command.Parameters.AddWithValue("$activity", activityId);
        return StoredMeasurement.ReadTargets(command).GetValueOrDefault(activityId) ?? [];
    }
}
