using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kynex.Core.Backup;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using static Kynex.Infrastructure.Backup.JsonValues;

namespace Kynex.Infrastructure.Backup;

/// <summary>The JSON of the settings in the library entry.</summary>
internal static class SettingsJson
{
    /// <summary>Writes the settings. A setting that the user did not set is null.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="settings">The settings.</param>
    public static void WriteSettings(Utf8JsonWriter writer, BackupSettings settings)
    {
        writer.WriteStartObject();
        if (settings.Units is { } units)
        {
            writer.WriteStartObject("units");
            writer.WriteString("weight", DisplaySettingRows.ToText(units.Weight));
            writer.WriteString("distance", DisplaySettingRows.ToText(units.Distance));
            writer.WriteEndObject();
        }
        else
        {
            writer.WriteNull("units");
        }

        WriteOptionalSeconds(writer, "globalRest", settings.GlobalRest);
        if (settings.Zones is { } zones)
        {
            writer.WriteStartObject("zones");
            WriteOptionalNumber(writer, "age", zones.Age);
            WriteOptionalNumber(writer, "maximum", zones.MaximumBpm);
            writer.WriteStartArray("percents");
            foreach (int percent in zones.Percents)
            {
                writer.WriteNumberValue(percent);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        else
        {
            writer.WriteNull("zones");
        }

        writer.WriteStartArray("exerciseRests");
        foreach (KeyValuePair<Guid, TimeSpan> rest in settings.ExerciseRests.OrderBy(static rest => rest.Key))
        {
            writer.WriteStartObject();
            WriteId(writer, "exercise", rest.Key);
            WriteOptionalSeconds(writer, SECONDS, rest.Value);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("favorites");
        foreach (Guid favorite in settings.Favorites.Order())
        {
            writer.WriteStringValue(StoredValue.ToText(favorite));
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>Reads the settings.</summary>
    /// <param name="element">The JSON object.</param>
    /// <returns>The settings.</returns>
    /// <exception cref="InvalidDataException">A value is not valid.</exception>
    public static BackupSettings ReadSettings(JsonElement element)
    {
        DisplayUnits? units = null;
        if (!IsNull(element, "units"))
        {
            JsonElement value = Property(element, "units");
            units = new DisplayUnits(DisplaySettingRows.ToWeightUnit(Text(value, "weight")), DisplaySettingRows.ToDistanceUnit(Text(value, "distance")));
        }

        ZoneSettings? zones = null;
        if (!IsNull(element, "zones"))
        {
            JsonElement value = Property(element, "zones");
            List<int> percents = Array(value, "percents").ConvertAll(static percent => percent.GetInt32());
            zones = ZoneSettings.TryCreate(OptionalInt(value, "age"), OptionalInt(value, "maximum"), percents, out ZoneSettings? settings)
                ? settings
                : throw new InvalidDataException("The backup zone settings are not valid.");
        }

        Dictionary<Guid, TimeSpan> rests = [];
        foreach (JsonElement rest in Array(element, "exerciseRests"))
        {
            if (!rests.TryAdd(Id(rest, "exercise"), Rest(rest, SECONDS)))
            {
                throw new InvalidDataException("A backup exercise has two rest overrides.");
            }
        }

        HashSet<Guid> favorites = [];
        foreach (JsonElement favorite in Array(element, "favorites"))
        {
            if (!favorites.Add(Guid.ParseExact(favorite.GetString() ?? string.Empty, "D")))
            {
                throw new InvalidDataException("A backup favorite is there two times.");
            }
        }

        return new BackupSettings(units, OptionalRest(element, "globalRest"), zones, rests, favorites);
    }
}
