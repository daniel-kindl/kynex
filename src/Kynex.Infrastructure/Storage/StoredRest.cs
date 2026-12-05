using System;
using System.IO;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>Converts a rest timer to and from its stored columns.</summary>
internal static class StoredRest
{
    private const int MAXIMUM_SECONDS = 86_400;

    /// <summary>Reads a rest row: the activity in column 0, the start in column 1 and the duration in seconds in column 2.</summary>
    /// <param name="reader">The reader on the rest row.</param>
    /// <param name="start">The start instant from column 1.</param>
    /// <returns>The rest timer.</returns>
    /// <exception cref="InvalidDataException">The duration is not valid.</exception>
    public static RestTimer Read(SqliteDataReader reader, DateTimeOffset start)
    {
        int seconds = reader.GetInt32(2);
        return seconds is >= 0 and <= MAXIMUM_SECONDS
            ? new RestTimer(Guid.Parse(reader.GetString(0)), start, TimeSpan.FromSeconds(seconds))
            : throw new InvalidDataException("The store has a rest duration that is not valid.");
    }

    public static long Seconds(RestTimer rest)
    {
        return ToSeconds(rest.Duration);
    }

    public static long ToSeconds(TimeSpan rest)
    {
        return (long)rest.TotalSeconds;
    }

    /// <summary>Gives the value for an optional rest column: the seconds, or NULL.</summary>
    /// <param name="rest">The rest, or null.</param>
    /// <returns>The column value.</returns>
    public static object ToColumn(TimeSpan? rest)
    {
        return rest is { } value ? ToSeconds(value) : DBNull.Value;
    }

    /// <summary>Reads an optional rest column.</summary>
    /// <param name="reader">The reader on the row.</param>
    /// <param name="column">The column with the seconds or NULL.</param>
    /// <returns>The rest, or null.</returns>
    /// <exception cref="InvalidDataException">The value is not valid.</exception>
    public static TimeSpan? ReadOptional(SqliteDataReader reader, int column)
    {
        return reader.IsDBNull(column) ? null : FromSeconds(reader.GetInt64(column));
    }

    /// <summary>Reads the result of a rest query: the seconds, or no row.</summary>
    /// <param name="value">The scalar result.</param>
    /// <returns>The rest, or null when there is no row.</returns>
    /// <exception cref="InvalidDataException">The value is not valid.</exception>
    public static TimeSpan? FromScalar(object? value)
    {
        return value is long seconds ? FromSeconds(seconds) : null;
    }

    private static TimeSpan FromSeconds(long seconds)
    {
        return seconds is >= 0 and <= MAXIMUM_SECONDS
            ? TimeSpan.FromSeconds(seconds)
            : throw new InvalidDataException("The store has a rest that is not valid.");
    }
}
