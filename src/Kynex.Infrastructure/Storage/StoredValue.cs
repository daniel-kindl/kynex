using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Kynex.Infrastructure.Storage;

/// <summary>Converts identifiers and instants to and from their stored text, and checks upserts.</summary>
internal static class StoredValue
{
    private const string INSTANT_FORMAT = "O";

    public static string ToText(Guid id)
    {
        return id.ToString("D", CultureInfo.InvariantCulture);
    }

    public static string ToText(DateTimeOffset instant)
    {
        return instant.ToUniversalTime().ToString(INSTANT_FORMAT, CultureInfo.InvariantCulture);
    }

    public static DateTimeOffset ToInstant(string text)
    {
        return DateTimeOffset.ParseExact(text, INSTANT_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None);
    }

    /// <summary>
    /// Runs an upsert that updates only a row of the same owner. No changed row means that another
    /// session or activity owns the identifier. That is a constraint failure, so the transaction rolls back.
    /// </summary>
    /// <param name="command">The upsert command.</param>
    /// <exception cref="SqliteException">Another session or activity owns the identifier.</exception>
    public static void RequireOneRow(SqliteCommand command)
    {
        if (command.ExecuteNonQuery() != 1)
        {
            throw new SqliteException("Another session or activity owns the identifier.", raw.SQLITE_CONSTRAINT);
        }
    }

    /// <summary>Writes identifiers as a JSON array of strings, for the SQLite function json_each.</summary>
    /// <param name="ids">The identifiers.</param>
    /// <returns>The JSON array.</returns>
    /// <remarks>The writer needs no reflection, so the trimmed Android app can run it.</remarks>
    public static string ToJson(IEnumerable<Guid> ids)
    {
        ArrayBufferWriter<byte> buffer = new();
        using (Utf8JsonWriter writer = new(buffer))
        {
            writer.WriteStartArray();
            foreach (Guid id in ids)
            {
                writer.WriteStringValue(ToText(id));
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
