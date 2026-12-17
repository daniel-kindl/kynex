using System;
using System.Collections.Generic;
using System.IO;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// Reads and writes the working sets in the transaction of a session unit: the sets of one session, the sets of one
/// exercise in the completed sessions (AC-008, AC-039), and the save of one set. Each read maps a row in the same way.
/// </summary>
/// <param name="createCommand">Creates a command in the transaction of the unit.</param>
internal sealed class SetRows(Func<SqliteCommand> createCommand)
{
    /// <summary>The columns that <see cref="ReadSet"/> reads, in its order, from the set as s and its activity as a.</summary>
    private const string SET_COLUMNS =
        "s.activity_id, s.id, a.measurement_form, s.weight_kilograms, s.repetitions, s.duration_seconds, s.completed_utc, s.warmup, s.rest_seconds";

    /// <summary>Reads the sets of a session, by activity identifier, in set order.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The sets of each activity.</returns>
    /// <exception cref="InvalidDataException">A row has a value that the store does not write.</exception>
    public Dictionary<string, List<WorkingSet>> Read(string sessionId)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT " + SET_COLUMNS + " "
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

            activitySets.Add(ReadSet(reader));
        }

        return sets;
    }

    /// <summary>
    /// Reads each set of the activities of an exercise in the completed sessions, the warm-up sets too. An exercise with an
    /// identifier matches by the identifier, else by the name among the activities with no identifier, as
    /// <see cref="Core.Progress.ExerciseKey"/> does. The places are the stored ordinals of the activity and the set.
    /// </summary>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The sets, in no fixed order.</returns>
    /// <exception cref="InvalidDataException">A row has a value that the store does not write.</exception>
    public IReadOnlyList<ExerciseSet> ListCompletedOf(ExerciseSnapshot exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT " + SET_COLUMNS + ", a.session_id, a.ordinal, s.ordinal "
            + "FROM working_set AS s JOIN session_activity AS a ON a.id = s.activity_id JOIN workout_session AS w ON w.id = a.session_id "
            + "WHERE w.state = 'completed' "
            + "AND (a.exercise_id = $id OR ($id IS NULL AND a.exercise_id IS NULL AND a.exercise_name = $name));";
        _ = command.Parameters.AddWithValue("$id", exercise.ExerciseId is { } id ? StoredValue.ToText(id) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$name", exercise.Name);
        using SqliteDataReader reader = command.ExecuteReader();
        List<ExerciseSet> sets = [];
        while (reader.Read())
        {
            sets.Add(new ExerciseSet(Guid.Parse(reader.GetString(9)), reader.GetInt64(10), reader.GetInt64(11), ReadSet(reader)));
        }

        return sets;
    }

    /// <summary>Saves a set of an activity, or updates it when the activity already has it.</summary>
    /// <param name="activityId">The activity.</param>
    /// <param name="ordinal">The place of the set in the activity.</param>
    /// <param name="set">The set.</param>
    /// <exception cref="SqliteException">Another activity owns the set identifier.</exception>
    public void Save(string activityId, int ordinal, WorkingSet set)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, duration_seconds, completed_utc, warmup, rest_seconds) "
            + "VALUES ($id, $activity, $ordinal, $weight, $repetitions, $duration, $completed, $warmup, $rest) "
            + "ON CONFLICT (id) DO UPDATE SET "
            + "ordinal = excluded.ordinal, "
            + "weight_kilograms = excluded.weight_kilograms, "
            + "repetitions = excluded.repetitions, "
            + "duration_seconds = excluded.duration_seconds, "
            + "completed_utc = excluded.completed_utc, "
            + "warmup = excluded.warmup, rest_seconds = excluded.rest_seconds "
            + "WHERE working_set.activity_id = excluded.activity_id;";
        _ = command.Parameters.AddWithValue("$id", StoredValue.ToText(set.Id));
        _ = command.Parameters.AddWithValue("$activity", activityId);
        _ = command.Parameters.AddWithValue("$ordinal", ordinal);
        StoredMeasurement.AddMeasurement(command, set.Measurement);
        _ = command.Parameters.AddWithValue("$completed", StoredValue.ToText(set.CompletedAt));
        _ = command.Parameters.AddWithValue("$warmup", set.IsWarmup ? 1 : 0);
        _ = command.Parameters.AddWithValue("$rest", set.InitialRest is { } rest ? (long)rest.TotalSeconds : DBNull.Value);
        StoredValue.RequireOneRow(command);
    }

    /// <summary>
    /// Reads a set from a row that starts with the set columns: the set identifier in column 1, the measurement form and
    /// values in columns 2 to 5, the completion in column 6 and the warm-up flag in column 7.
    /// </summary>
    /// <param name="reader">The reader on the row.</param>
    /// <returns>The set.</returns>
    /// <exception cref="InvalidDataException">The row has a value that the store does not write.</exception>
    private static WorkingSet ReadSet(SqliteDataReader reader)
    {
        return new WorkingSet(
            Guid.Parse(reader.GetString(1)),
            StoredMeasurement.ReadMeasurement(reader),
            StoredValue.ToInstant(reader.GetString(6)))
        {
            InitialRest = reader.IsDBNull(8) ? null : ReadRest(reader.GetInt64(8)),
            IsWarmup = reader.GetInt64(7) switch
            {
                0 => false,
                1 => true,
                _ => throw new InvalidDataException("The store has a set with a warm-up value that is not 0 or 1."),
            },
        };
    }
    private static TimeSpan ReadRest(long seconds)
    {
        return seconds >= 0 && seconds <= RestTimer.Maximum.Ticks / TimeSpan.TicksPerSecond
            ? TimeSpan.FromSeconds(seconds)
            : throw new InvalidDataException("Invalid set rest duration.");
    }
}
