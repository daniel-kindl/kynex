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
        return (long)rest.Duration.TotalSeconds;
    }
}
