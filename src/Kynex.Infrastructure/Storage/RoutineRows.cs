using System;
using System.Collections.Generic;
using System.IO;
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
        DeleteRemovedRoutineActivities(routineId, StoredValue.ToJson(routine.Activities.Where(static activity => !activity.IsCardio).Select(static activity => activity.Id)));
        DeleteRemovedRoutineCardio(routineId, StoredValue.ToJson(routine.Activities.Where(static activity => activity.IsCardio).Select(static activity => activity.Id)));
        ParkRoutineActivityOrdinals(routineId);
        ParkRoutineCardioOrdinals(routineId);
        for (int ordinal = 0; ordinal < routine.Activities.Count; ordinal++)
        {
            RoutineActivity activity = routine.Activities[ordinal];
            if (activity.IsCardio)
            {
                SaveRoutineCardio(routineId, ordinal, activity.Id, activity.CardioType.Value);
                continue;
            }

            string activityId = StoredValue.ToText(activity.Id);
            SaveRoutineActivity(routineId, ordinal, activity.Id, activity.Exercise, activity.Rest);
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
        DeleteRemovedRoutineCardio(id, "[]");
        using SqliteCommand command = createCommand();
        command.CommandText = "DELETE FROM routine WHERE id = $id;";
        _ = command.Parameters.AddWithValue("$id", id);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Reads the strength and the cardio activities of a routine. They share one order.</summary>
    /// <param name="routineId">The routine.</param>
    /// <returns>The activities, in order.</returns>
    /// <exception cref="InvalidDataException">A strength activity and a cardio activity are at the same place.</exception>
    private List<RoutineActivity> ReadRoutineActivities(string routineId)
    {
        Dictionary<string, List<SetMeasurement>> targets = ReadRoutineTargets(routineId);
        SortedDictionary<long, RoutineActivity> activities = ReadRoutineCardio(routineId);
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT id, exercise_name, measurement_form, exercise_id, builtin_key, rest_seconds, ordinal FROM routine_activity "
            + "WHERE routine_id = $id ORDER BY ordinal;";
        _ = command.Parameters.AddWithValue("$id", routineId);
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            string id = reader.GetString(0);
            ExerciseSnapshot exercise = StoredMeasurement.ReadSnapshot(reader);
            RoutineActivity activity = new(Guid.Parse(id), exercise, targets.GetValueOrDefault(id, []), StoredRest.ReadOptional(reader, 5));
            if (!activities.TryAdd(reader.GetInt64(6), activity))
            {
                throw new InvalidDataException("The store has a strength activity and a cardio activity at the same place of a routine.");
            }
        }

        return [.. activities.Values];
    }

    private SortedDictionary<long, RoutineActivity> ReadRoutineCardio(string routineId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT id, ordinal, cardio_type FROM routine_cardio WHERE routine_id = $id ORDER BY ordinal;";
        _ = command.Parameters.AddWithValue("$id", routineId);
        using SqliteDataReader reader = command.ExecuteReader();
        SortedDictionary<long, RoutineActivity> activities = [];
        while (reader.Read())
        {
            activities.Add(reader.GetInt64(1), new RoutineActivity(Guid.Parse(reader.GetString(0)), StoredCardio.ToType(reader.GetString(2))));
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

    private void DeleteRemovedRoutineCardio(string routineId, string keptActivityIds)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "DELETE FROM routine_cardio "
            + "WHERE routine_id = $id AND id NOT IN (SELECT value FROM json_each($kept));";
        _ = command.Parameters.AddWithValue("$id", routineId);
        _ = command.Parameters.AddWithValue("$kept", keptActivityIds);
        _ = command.ExecuteNonQuery();
    }

    private void ParkRoutineCardioOrdinals(string routineId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "UPDATE routine_cardio SET ordinal = -1 - ordinal WHERE routine_id = $id;";
        _ = command.Parameters.AddWithValue("$id", routineId);
        _ = command.ExecuteNonQuery();
    }

    private void SaveRoutineCardio(string routineId, int ordinal, Guid activityId, CardioType type)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO routine_cardio (id, routine_id, ordinal, cardio_type) VALUES ($id, $routine, $ordinal, $type) "
            + "ON CONFLICT (id) DO UPDATE SET ordinal = excluded.ordinal, cardio_type = excluded.cardio_type "
            + "WHERE routine_cardio.routine_id = excluded.routine_id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(activityId));
        _ = command.Parameters.AddWithValue("$routine", routineId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        _ = command.Parameters.AddWithValue("$type", StoredCardio.ToText(type));
        StoredValue.RequireOneRow(command);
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

    private void SaveRoutineActivity(string routineId, int ordinal, Guid activityId, ExerciseSnapshot exercise, TimeSpan? rest)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO routine_activity (id, routine_id, ordinal, exercise_name, measurement_form, exercise_id, builtin_key, rest_seconds) "
            + "VALUES ($id, $routine, $ordinal, $name, $form, $exercise, $key, $rest) "
            + "ON CONFLICT (id) DO UPDATE SET ordinal = excluded.ordinal, exercise_name = excluded.exercise_name, "
            + "measurement_form = excluded.measurement_form, exercise_id = excluded.exercise_id, builtin_key = excluded.builtin_key, "
            + "rest_seconds = excluded.rest_seconds "
            + "WHERE routine_activity.routine_id = excluded.routine_id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(activityId));
        _ = command.Parameters.AddWithValue("$routine", routineId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        _ = command.Parameters.AddWithValue("$name", exercise.Name);
        _ = command.Parameters.AddWithValue("$form", StoredForm.ToText(exercise.Form));
        _ = command.Parameters.AddWithValue("$exercise", exercise.ExerciseId is { } exerciseId ? StoredValue.ToText(exerciseId) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$key", exercise.BuiltInKey is { } key ? key : DBNull.Value);
        _ = command.Parameters.AddWithValue("$rest", StoredRest.ToColumn(rest));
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
