using System;
using System.IO;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Reads and writes the display units in the transaction of a session unit.</summary>
internal static class DisplaySettingRows
{
    private const string KILOGRAMS = "kg";
    private const string POUNDS = "lb";
    private const string KILOMETRES = "km";
    private const string MILES = "mi";

    /// <summary>Reads the display units.</summary>
    /// <param name="createCommand">Creates a command in the transaction of the unit.</param>
    /// <returns>The units, or null when the user did not set them.</returns>
    /// <exception cref="InvalidDataException">The row has an unknown unit.</exception>
    public static DisplayUnits? Find(Func<SqliteCommand> createCommand)
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT weight_unit, distance_unit FROM display_setting WHERE id = 1;";
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read()
            ? new DisplayUnits(ToWeightUnit(reader.GetString(0)), ToDistanceUnit(reader.GetString(1)))
            : null;
    }

    /// <summary>Writes the display units.</summary>
    /// <param name="createCommand">Creates a command in the transaction of the unit.</param>
    /// <param name="units">The units.</param>
    public static void Save(Func<SqliteCommand> createCommand, DisplayUnits units)
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "INSERT INTO display_setting (id, weight_unit, distance_unit) VALUES (1, $weight, $distance) "
            + "ON CONFLICT (id) DO UPDATE SET weight_unit = excluded.weight_unit, distance_unit = excluded.distance_unit;";
        _ = command.Parameters.AddWithValue("$weight", ToText(units.Weight));
        _ = command.Parameters.AddWithValue("$distance", ToText(units.Distance));
        _ = command.ExecuteNonQuery();
    }

    internal static string ToText(WeightUnit unit)
    {
        return unit == WeightUnit.Pounds ? POUNDS : KILOGRAMS;
    }

    internal static string ToText(DistanceUnit unit)
    {
        return unit == DistanceUnit.Miles ? MILES : KILOMETRES;
    }

    internal static WeightUnit ToWeightUnit(string text)
    {
        return text switch
        {
            KILOGRAMS => WeightUnit.Kilograms,
            POUNDS => WeightUnit.Pounds,
            _ => throw new InvalidDataException("The store has an unknown weight unit."),
        };
    }

    internal static DistanceUnit ToDistanceUnit(string text)
    {
        return text switch
        {
            KILOMETRES => DistanceUnit.Kilometres,
            MILES => DistanceUnit.Miles,
            _ => throw new InvalidDataException("The store has an unknown distance unit."),
        };
    }
}
