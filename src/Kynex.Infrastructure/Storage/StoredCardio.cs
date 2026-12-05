using System;
using System.IO;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Converts cardio values to and from their stored columns.</summary>
internal static class StoredCardio
{
    public static string ToText(CardioType type)
    {
        return type switch
        {
            CardioType.IndoorCycling => "indoor-cycling",
            CardioType.Running => "running",
            CardioType.Walking => "walking",
            CardioType.GenericCardio => "generic-cardio",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, message: null),
        };
    }

    public static object DistanceValue(CardioEntry cardio)
    {
        return cardio.Distance is { } distance ? distance.Metres : DBNull.Value;
    }

    public static object ResistanceValue(CardioEntry cardio)
    {
        return cardio.Resistance is { } resistance ? resistance.Level : DBNull.Value;
    }

    public static object HeartRateValue(HeartRateBpm? heartRate)
    {
        return heartRate is { } value ? value.BeatsPerMinute : DBNull.Value;
    }

    /// <summary>
    /// Reads a cardio row. The row has the type in column 2, the distance in column 3, the resistance in column 4, and the
    /// average and peak heart rate in columns 7 and 8.
    /// </summary>
    /// <param name="reader">The reader on the cardio row.</param>
    /// <returns>The cardio values. A NULL value is absent.</returns>
    /// <exception cref="InvalidDataException">A value is not valid.</exception>
    public static CardioEntry Read(SqliteDataReader reader)
    {
        return new CardioEntry(ToType(reader.GetString(2)), ReadDistance(reader), ReadResistance(reader), ReadHeartRate(reader, 7), ReadHeartRate(reader, 8));
    }

    private static Distance? ReadDistance(SqliteDataReader reader)
    {
        return reader.IsDBNull(3) switch
        {
            true => null,
            false when Distance.TryFromMetres(reader.GetInt32(3), out Distance? distance) => distance,
            false => throw new InvalidDataException("The store has a cardio distance that is not valid."),
        };
    }

    private static Resistance? ReadResistance(SqliteDataReader reader)
    {
        return reader.IsDBNull(4) switch
        {
            true => null,
            false when Resistance.TryFromLevel(reader.GetInt32(4), out Resistance? resistance) => resistance,
            false => throw new InvalidDataException("The store has a cardio resistance that is not valid."),
        };
    }

    private static HeartRateBpm? ReadHeartRate(SqliteDataReader reader, int column)
    {
        return reader.IsDBNull(column) switch
        {
            true => null,
            false when HeartRateBpm.TryFromBeatsPerMinute(reader.GetInt32(column), out HeartRateBpm? heartRate) => heartRate,
            false => throw new InvalidDataException("The store has a cardio heart rate that is not valid."),
        };
    }

    private static CardioType ToType(string text)
    {
        return text switch
        {
            "indoor-cycling" => CardioType.IndoorCycling,
            "running" => CardioType.Running,
            "walking" => CardioType.Walking,
            "generic-cardio" => CardioType.GenericCardio,
            _ => throw new InvalidDataException("The store has a cardio type that this build does not know."),
        };
    }
}
