using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// The values of the JSON of a backup file. Each value has the text that the store keeps, so a value round-trips with no
/// change. The readers need each property, also when its value is null. The writers and the readers need no reflection, so
/// the trimmed Android app can run them.
/// </summary>
internal static class JsonValues
{
    /// <summary>The name of the revision property.</summary>
    internal const string REVISION = "revision";

    /// <summary>The name of the seconds property.</summary>
    internal const string SECONDS = "seconds";

    private const string WEIGHT = "weight";
    private const string REPS = "reps";

    internal static void WriteId(Utf8JsonWriter writer, string name, Guid id)
    {
        writer.WriteString(name, StoredValue.ToText(id));
    }

    internal static void WriteOptionalId(Utf8JsonWriter writer, string name, Guid? id)
    {
        if (id is { } value)
        {
            WriteId(writer, name, value);
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    internal static void WriteInstant(Utf8JsonWriter writer, string name, DateTimeOffset instant)
    {
        writer.WriteString(name, StoredValue.ToText(instant));
    }

    internal static void WriteOptionalInstant(Utf8JsonWriter writer, string name, DateTimeOffset? instant)
    {
        if (instant is { } value)
        {
            WriteInstant(writer, name, value);
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    internal static void WriteOptionalNumber(Utf8JsonWriter writer, string name, long? number)
    {
        if (number is { } value)
        {
            writer.WriteNumber(name, value);
        }
        else
        {
            writer.WriteNull(name);
        }
    }

    internal static void WriteOptionalText(Utf8JsonWriter writer, string name, string? text)
    {
        if (text is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            writer.WriteString(name, text);
        }
    }

    internal static void WriteOptionalSeconds(Utf8JsonWriter writer, string name, TimeSpan? duration)
    {
        WriteOptionalNumber(writer, name, duration is { } value ? StoredRest.ToSeconds(value) : null);
    }

    internal static void WriteMeasurement(Utf8JsonWriter writer, SetMeasurement measurement)
    {
        WriteOptionalText(writer, WEIGHT, measurement.Weight?.Kilograms.ToString(CultureInfo.InvariantCulture));
        WriteOptionalNumber(writer, REPS, measurement.Repetitions?.Count);
        WriteOptionalNumber(writer, SECONDS, measurement.Duration?.Seconds);
    }

    internal static JsonElement Property(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object
            ? element.GetProperty(name)
            : throw new InvalidDataException("A backup record is not a JSON object.");
    }

    internal static bool IsNull(JsonElement element, string name)
    {
        return Property(element, name).ValueKind == JsonValueKind.Null;
    }

    internal static string Text(JsonElement element, string name)
    {
        return Property(element, name).GetString() ?? throw new InvalidDataException("A backup text is null.");
    }

    internal static string? OptionalText(JsonElement element, string name)
    {
        return IsNull(element, name) ? null : Text(element, name);
    }

    internal static Guid Id(JsonElement element, string name)
    {
        return Guid.ParseExact(Text(element, name), "D");
    }

    internal static Guid? OptionalId(JsonElement element, string name)
    {
        return IsNull(element, name) ? null : Id(element, name);
    }

    internal static DateTimeOffset Instant(JsonElement element, string name)
    {
        return StoredValue.ToInstant(Text(element, name));
    }

    internal static DateTimeOffset? OptionalInstant(JsonElement element, string name)
    {
        return IsNull(element, name) ? null : Instant(element, name);
    }

    internal static int Int(JsonElement element, string name)
    {
        return Property(element, name).GetInt32();
    }

    internal static long Long(JsonElement element, string name)
    {
        return Property(element, name).GetInt64();
    }

    internal static int? OptionalInt(JsonElement element, string name)
    {
        return IsNull(element, name) ? null : Int(element, name);
    }

    internal static bool Bool(JsonElement element, string name)
    {
        return Property(element, name).GetBoolean();
    }

    internal static TimeSpan? OptionalRest(JsonElement element, string name)
    {
        return IsNull(element, name) ? null : Rest(element, name);
    }

    internal static TimeSpan Rest(JsonElement element, string name)
    {
        long seconds = Long(element, name);
        return seconds >= 0 && seconds <= RestTimer.Maximum.Ticks / TimeSpan.TicksPerSecond
            ? TimeSpan.FromSeconds(seconds)
            : throw new InvalidDataException("A backup rest is not valid.");
    }

    internal static List<JsonElement> Array(JsonElement element, string name)
    {
        JsonElement array = Property(element, name);
        return array.ValueKind == JsonValueKind.Array ? [.. array.EnumerateArray()] : throw new InvalidDataException("A backup list is not a JSON array.");
    }

    internal static SetMeasurement ReadMeasurement(JsonElement element, MeasurementForm form)
    {
        Weight? weight = null;
        Repetitions? repetitions = null;
        Duration? duration = null;
        bool valid =
            (OptionalText(element, WEIGHT) is not { } kilograms
                || Weight.TryFromKilograms(decimal.Parse(kilograms, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture), out weight))
            && (OptionalInt(element, REPS) is not { } count || Repetitions.TryFromCount(count, out repetitions))
            && (OptionalInt(element, SECONDS) is not { } seconds || Duration.TryFromSeconds(seconds, out duration));
        return valid && SetMeasurement.TryCreate(form, weight, repetitions, duration, out SetMeasurement? measurement)
            ? measurement
            : throw new InvalidDataException("A backup set does not match its measurement form.");
    }

    internal static List<SetMeasurement> ReadTargets(JsonElement element, MeasurementForm form)
    {
        return Array(element, "targets").ConvertAll(target => ReadMeasurement(target, form));
    }

    internal static void WriteTargets(Utf8JsonWriter writer, IReadOnlyList<SetMeasurement> targets)
    {
        writer.WriteStartArray("targets");
        foreach (SetMeasurement target in targets)
        {
            writer.WriteStartObject();
            WriteMeasurement(writer, target);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    internal static void WriteSnapshot(Utf8JsonWriter writer, ExerciseSnapshot exercise)
    {
        writer.WriteStartObject("exercise");
        WriteOptionalId(writer, "id", exercise.ExerciseId);
        WriteOptionalText(writer, "key", exercise.BuiltInKey);
        writer.WriteString("name", exercise.Name);
        writer.WriteString("form", StoredForm.ToText(exercise.Form));
        writer.WriteEndObject();
    }

    internal static ExerciseSnapshot ReadSnapshot(JsonElement element)
    {
        JsonElement exercise = Property(element, "exercise");
        string name = Text(exercise, "name");
        return string.IsNullOrWhiteSpace(name)
            ? throw new InvalidDataException("A backup exercise snapshot has no name.")
            : new ExerciseSnapshot(OptionalId(exercise, "id"), OptionalText(exercise, "key"), name, StoredForm.ToForm(Text(exercise, "form")));
    }
}
