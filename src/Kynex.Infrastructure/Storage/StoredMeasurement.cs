using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes exercise snapshots and set values, which sessions and routines both store.</summary>
internal static class StoredMeasurement
{
    /// <summary>Reads the exercise snapshot of an activity row: the name in column 1, the form in column 2, the exercise identifier in column 3 and the built-in key in column 4.</summary>
    /// <param name="reader">The reader on the activity row.</param>
    /// <returns>The snapshot.</returns>
    /// <exception cref="InvalidDataException">The row has no exercise name or an unknown form.</exception>
    public static ExerciseSnapshot ReadSnapshot(SqliteDataReader reader)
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
    public static SetMeasurement ReadMeasurement(SqliteDataReader reader)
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

    /// <summary>Reads target rows: the activity in column 0, the form in column 2 and the values in columns 3 to 5.</summary>
    /// <param name="command">The query.</param>
    /// <returns>The targets of each activity, in order.</returns>
    public static Dictionary<string, List<SetMeasurement>> ReadTargets(SqliteCommand command)
    {
        using SqliteDataReader reader = command.ExecuteReader();
        Dictionary<string, List<SetMeasurement>> targets = [with(StringComparer.Ordinal)];
        while (reader.Read())
        {
            string activityId = reader.GetString(0);
            if (!targets.TryGetValue(activityId, out List<SetMeasurement>? activityTargets))
            {
                activityTargets = [];
                targets.Add(activityId, activityTargets);
            }

            activityTargets.Add(ReadMeasurement(reader));
        }

        return targets;
    }

    /// <summary>Adds the values of a measurement as the parameters $weight, $repetitions and $duration. An absent value is null.</summary>
    /// <param name="command">The command.</param>
    /// <param name="measurement">The measurement.</param>
    public static void AddMeasurement(SqliteCommand command, SetMeasurement measurement)
    {
        _ = command.Parameters.AddWithValue(
            "$weight",
            measurement.Weight is { } weight ? weight.Kilograms.ToString(CultureInfo.InvariantCulture) : DBNull.Value);
        _ = command.Parameters.AddWithValue("$repetitions", measurement.Repetitions is { } repetitions ? repetitions.Count : DBNull.Value);
        _ = command.Parameters.AddWithValue("$duration", measurement.Duration is { } duration ? duration.Seconds : DBNull.Value);
    }
}
