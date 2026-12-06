using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kynex.Core.Backup;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using static Kynex.Infrastructure.Backup.JsonValues;

namespace Kynex.Infrastructure.Backup;

/// <summary>The JSON of the library entry: exercises, routines, schedule, settings, sensors and tombstones.</summary>
internal static class LibraryJson
{
    /// <summary>Writes the library entry as one JSON object.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="library">The library.</param>
    public static void WriteLibrary(Utf8JsonWriter writer, BackupLibrary library)
    {
        writer.WriteStartObject();
        writer.WriteStartArray("customExercises");
        foreach (ExerciseDefinition exercise in library.CustomExercises.OrderBy(static exercise => exercise.Id))
        {
            WriteExercise(writer, exercise);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("routines");
        foreach (Routine routine in library.Routines.OrderBy(static routine => routine.Id))
        {
            WriteRoutine(writer, routine);
        }

        writer.WriteEndArray();
        writer.WritePropertyName("schedule");
        SettingsJson.WriteSchedule(writer, library.Schedule);
        writer.WritePropertyName("settings");
        SettingsJson.WriteSettings(writer, library.Settings);
        writer.WriteStartArray("sensors");
        foreach (HeartRateSensor sensor in library.Sensors.OrderBy(static sensor => sensor.Address, StringComparer.Ordinal))
        {
            writer.WriteStartObject();
            writer.WriteString("address", sensor.Address);
            writer.WriteString("name", sensor.Name);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("tombstones");
        foreach (WorkoutTombstone tombstone in library.Tombstones.OrderBy(static tombstone => tombstone.SessionId))
        {
            writer.WriteStartObject();
            WriteId(writer, "id", tombstone.SessionId);
            writer.WriteNumber(REVISION, tombstone.Revision);
            WriteInstant(writer, "deleted", tombstone.DeletedAt);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>Reads the library entry.</summary>
    /// <param name="element">The JSON object.</param>
    /// <returns>The library.</returns>
    /// <exception cref="InvalidDataException">A value is not valid.</exception>
    public static BackupLibrary ReadLibrary(JsonElement element)
    {
        List<WorkoutTombstone> tombstones = Array(element, "tombstones").ConvertAll(static tombstone => new WorkoutTombstone(Id(tombstone, "id"), Long(tombstone, REVISION), Instant(tombstone, "deleted")));
        return tombstones.TrueForAll(static tombstone => tombstone.Revision >= 2)
            ? new BackupLibrary(
                Array(element, "customExercises").ConvertAll(ReadExercise),
                Array(element, "routines").ConvertAll(ReadRoutine),
                SettingsJson.ReadSchedule(Property(element, "schedule")),
                SettingsJson.ReadSettings(Property(element, "settings")),
                Array(element, "sensors").ConvertAll(static sensor => new HeartRateSensor(Text(sensor, "address"), Text(sensor, "name"))),
                tombstones)
            : throw new InvalidDataException("A backup tombstone has a revision below 2.");
    }

    /// <summary>Writes a custom exercise.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="exercise">The exercise.</param>
    public static void WriteExercise(Utf8JsonWriter writer, ExerciseDefinition exercise)
    {
        writer.WriteStartObject();
        WriteId(writer, "id", exercise.Id);
        writer.WriteString("name", exercise.Name);
        writer.WriteString("form", StoredForm.ToText(exercise.Form));
        writer.WriteBoolean("archived", exercise.IsArchived);
        writer.WriteEndObject();
    }

    /// <summary>Writes a routine with its activities in order.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="routine">The routine.</param>
    public static void WriteRoutine(Utf8JsonWriter writer, Routine routine)
    {
        writer.WriteStartObject();
        WriteId(writer, "id", routine.Id);
        writer.WriteString("name", routine.Name);
        writer.WriteStartArray("activities");
        foreach (RoutineActivity activity in routine.Activities)
        {
            writer.WriteStartObject();
            WriteId(writer, "id", activity.Id);
            if (activity.CardioType is { } cardio)
            {
                writer.WriteString("cardio", StoredCardio.ToText(cardio));
            }
            else
            {
                WriteSnapshot(writer, activity.Exercise!);
                WriteOptionalSeconds(writer, "rest", activity.Rest);
                WriteTargets(writer, activity.Targets);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static ExerciseDefinition ReadExercise(JsonElement element)
    {
        string name = Text(element, "name");
        return string.IsNullOrWhiteSpace(name)
            ? throw new InvalidDataException("A backup custom exercise has no name.")
            : new ExerciseDefinition(Id(element, "id"), name, StoredForm.ToForm(Text(element, "form")), BuiltInKey: null, Bool(element, "archived"));
    }

    private static Routine ReadRoutine(JsonElement element)
    {
        List<RoutineActivity> activities = Array(element, "activities").ConvertAll(static activity =>
        {
            Guid id = Id(activity, "id");
            if (activity.TryGetProperty("cardio", out _))
            {
                return new RoutineActivity(id, StoredCardio.ToType(Text(activity, "cardio")));
            }

            ExerciseSnapshot exercise = ReadSnapshot(activity);
            return new RoutineActivity(id, exercise, ReadTargets(activity, exercise.Form), OptionalRest(activity, "rest"));
        });
        return Routine.Restore(Id(element, "id"), Text(element, "name"), activities);
    }
}
