using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes routines in the transaction of a session unit.</summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class RoutineRows(Func<SqliteCommand> createCommand)
{
    public Routine? Find(Guid routineId)
    {
        string id = StoredValue.ToText(routineId);
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT name FROM routine WHERE id = $id;";
        _ = command.Parameters.AddWithValue("$id", id);
        return command.ExecuteScalar() is string name
            ? Routine.Restore(routineId, name, ReadRoutineActivities(id))
            : null;
    }

    public IReadOnlyList<Routine> List()
    {
        List<Guid> ids = [];
        using (SqliteCommand command = createCommand())
        {
            command.CommandText = "SELECT id FROM routine ORDER BY name COLLATE NOCASE, id;";
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                ids.Add(Guid.Parse(reader.GetString(0)));
            }
        }

        return [.. ids.Select(id => Find(id)!)];
    }

    public void Save(Routine routine)
    {
        ArgumentNullException.ThrowIfNull(routine);
        string routineId = StoredValue.ToText(routine.Id);
        using (SqliteCommand command = createCommand())
        {
            command.CommandText =
                "INSERT INTO routine (id, name) VALUES ($id, $name) "
                + "ON CONFLICT (id) DO UPDATE SET name = excluded.name;";
            _ = command.Parameters.AddWithValue("$id", routineId);
            _ = command.Parameters.AddWithValue("$name", routine.Name);
            _ = command.ExecuteNonQuery();
        }

        DeleteRoutineTargets(routineId);
        DeleteRemovedRoutineActivities(routineId, StoredValue.ToJson(routine.Activities.Select(static activity => activity.Id)));
        ParkRoutineActivityOrdinals(routineId);
        for (int ordinal = 0; ordinal < routine.Activities.Count; ordinal++)
        {
            RoutineActivity activity = routine.Activities[ordinal];
            string activityId = StoredValue.ToText(activity.Id);
            SaveRoutineActivity(routineId, ordinal, activity);
            for (int targetOrdinal = 0; targetOrdinal < activity.Targets.Count; targetOrdinal++)
            {
                SaveRoutineTarget(activityId, targetOrdinal, activity.Targets[targetOrdinal]);
            }
        }
    }

    public void Delete(Guid routineId)
    {
        string id = StoredValue.ToText(routineId);
        DeleteRoutineTargets(id);
        DeleteRemovedRoutineActivities(id, "[]");
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM routine WHERE id = $id;";
        _ = command.Parameters.AddWithValue("$id", id);
        _ = command.ExecuteNonQuery();
    }

    private List<RoutineActivity> ReadRoutineActivities(string routineId)
    {
        Dictionary<string, List<SetMeasurement>> targets = ReadRoutineTargets(routineId);
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT id, exercise_name, measurement_form, exercise_id, builtin_key, rest_seconds FROM routine_activity "
            + "WHERE routine_id = $id ORDER BY ordinal;";
        _ = command.Parameters.AddWithValue("$id", routineId);
        using SqliteDataReader reader = command.ExecuteReader();
        List<RoutineActivity> activities = [];
        while (reader.Read())
        {
            string id = reader.GetString(0);
            ExerciseSnapshot exercise = StoredMeasurement.ReadSnapshot(reader);
            activities.Add(new RoutineActivity(Guid.Parse(id), exercise, targets.GetValueOrDefault(id, []), StoredRest.ReadOptional(reader, 5)));
        }

        return activities;
    }

    private Dictionary<string, List<SetMeasurement>> ReadRoutineTargets(string routineId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT t.activity_id, t.ordinal, a.measurement_form, t.weight_kilograms, t.repetitions, t.duration_seconds "
            + "FROM routine_target AS t JOIN routine_activity AS a ON a.id = t.activity_id "
            + "WHERE a.routine_id = $id ORDER BY a.ordinal, t.ordinal;";
        _ = command.Parameters.AddWithValue("$id", routineId);
        return StoredMeasurement.ReadTargets(command);
    }

    private void DeleteRoutineTargets(string routineId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "DELETE FROM routine_target "
            + "WHERE activity_id IN (SELECT id FROM routine_activity WHERE routine_id = $id);";
        _ = command.Parameters.AddWithValue("$id", routineId);
        _ = command.ExecuteNonQuery();
    }

    private void DeleteRemovedRoutineActivities(string routineId, string keptActivityIds)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "DELETE FROM routine_activity "
            + "WHERE routine_id = $id AND id NOT IN (SELECT value FROM json_each($kept));";
        _ = command.Parameters.AddWithValue("$id", routineId);
        _ = command.Parameters.AddWithValue("$kept", keptActivityIds);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Moves the stored positions of the routine activities to negative values, as the session save does.</summary>
    /// <param name="routineId">The routine.</param>
    private void ParkRoutineActivityOrdinals(string routineId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "UPDATE routine_activity SET ordinal = -1 - ordinal WHERE routine_id = $id;";
        _ = command.Parameters.AddWithValue("$id", routineId);
        _ = command.ExecuteNonQuery();
    }

    private void SaveRoutineActivity(string routineId, int ordinal, RoutineActivity activity)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO routine_activity (id, routine_id, ordinal, exercise_name, measurement_form, exercise_id, builtin_key, rest_seconds) "
            + "VALUES ($id, $routine, $ordinal, $name, $form, $exercise, $key, $rest) "
            + "ON CONFLICT (id) DO UPDATE SET ordinal = excluded.ordinal, exercise_name = excluded.exercise_name, "
            + "measurement_form = excluded.measurement_form, exercise_id = excluded.exercise_id, builtin_key = excluded.builtin_key, "
            + "rest_seconds = excluded.rest_seconds "
            + "WHERE routine_activity.routine_id = excluded.routine_id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(activity.Id));
        _ = command.Parameters.AddWithValue("$routine", routineId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        _ = command.Parameters.AddWithValue("$name", activity.Exercise.Name);
        _ = command.Parameters.AddWithValue("$form", StoredForm.ToText(activity.Form));
        _ = command.Parameters.AddWithValue("$exercise", activity.Exercise.ExerciseId is { } exerciseId ? StoredValue.ToText(exerciseId) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$key", activity.Exercise.BuiltInKey is { } key ? key : DBNull.Value);
        _ = command.Parameters.AddWithValue("$rest", StoredRest.ToColumn(activity.Rest));
        StoredValue.RequireOneRow(command);
    }

    private void SaveRoutineTarget(string activityId, int ordinal, SetMeasurement target)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO routine_target (activity_id, ordinal, weight_kilograms, repetitions, duration_seconds) "
            + "VALUES ($activity, $ordinal, $weight, $repetitions, $duration);";
        _ = command.Parameters.AddWithValue("$activity", activityId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        StoredMeasurement.AddMeasurement(command, target);
        _ = command.ExecuteNonQuery();
    }
}
