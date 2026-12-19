using System;
using System.Collections.Generic;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads the working sets of an exercise from the newest completed workout that has them (R5).</summary>
internal sealed partial class SqliteSessionUnit
{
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
    /// Finds the activity of the exercise in the newest completed session that has a working set of it. An activity with an
    /// identifier matches by the identifier or the built-in key. An activity from schema 1 has neither, so it matches by name
    /// and form.
    /// </summary>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The identifier of the activity, or null.</returns>
    private string? FindLastTimeActivity(ExerciseSnapshot exercise)
    {
        using SqliteCommand command = CreateCommand();
        command.CommandText =
            "SELECT a.id FROM session_activity AS a JOIN workout_session AS s ON s.id = a.session_id "
            + "WHERE s.state = 'completed' AND a.measurement_form = $form "
            + "AND (a.exercise_id = $id OR (a.builtin_key IS NOT NULL AND a.builtin_key = $key) "
            + "OR (a.exercise_id IS NULL AND a.builtin_key IS NULL AND a.exercise_name = $name COLLATE NOCASE)) "
            + "AND EXISTS (SELECT 1 FROM working_set AS w WHERE w.activity_id = a.id AND w.warmup = 0) "
            + "ORDER BY (SELECT min(p.started_utc) FROM session_active_period AS p WHERE p.session_id = s.id) DESC, s.id, a.ordinal LIMIT 1;";
        _ = command.Parameters.AddWithValue("$form", StoredForm.ToText(exercise.Form));
        _ = command.Parameters.AddWithValue("$id", exercise.ExerciseId is { } id ? StoredValue.ToText(id) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$key", (object?)exercise.BuiltInKey ?? DBNull.Value);
        _ = command.Parameters.AddWithValue("$name", exercise.Name);
        return command.ExecuteScalar() as string;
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
