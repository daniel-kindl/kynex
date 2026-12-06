using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Tests;

/// <summary>
/// The rows of each table of a test database, as text. A test compares a fixture from before a command with a fixture
/// from after it, to see each row that the command changed.
/// </summary>
internal static class StoreRows
{
    /// <summary>Reads each row of each table. A row is its column values, joined with " | ".</summary>
    /// <param name="database">The database.</param>
    /// <returns>Each table name with its rows, in sorted order.</returns>
    public static SortedDictionary<string, string[]> Read(TemporaryDatabase database)
    {
        using SqliteConnection connection = database.OpenRaw();
        List<string> tables = [];
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText = "SELECT name FROM sqlite_schema WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name;";
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                tables.Add(reader.GetString(0));
            }
        }

        return new SortedDictionary<string, string[]>(tables.ToDictionary(table => table, table => ReadTable(connection, table), StringComparer.Ordinal), StringComparer.Ordinal);
    }

    /// <summary>Gives each row that is only in the first fixture or only in the second fixture, with its table name.</summary>
    /// <param name="before">The fixture before the command.</param>
    /// <param name="after">The fixture after the command.</param>
    /// <returns>Each removed row as "- table: row" and each added row as "+ table: row".</returns>
    public static string[] Changes(SortedDictionary<string, string[]> before, SortedDictionary<string, string[]> after)
    {
        List<string> changes = [];
        foreach (string table in before.Keys.Union(after.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            string[] old = before.GetValueOrDefault(table, []);
            string[] next = after.GetValueOrDefault(table, []);
            changes.AddRange(old.Except(next, StringComparer.Ordinal).Select(row => "- " + table + ": " + row));
            changes.AddRange(next.Except(old, StringComparer.Ordinal).Select(row => "+ " + table + ": " + row));
        }

        return [.. changes];
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "The table name comes from sqlite_schema of a test database.")]
    private static string[] ReadTable(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM \"" + table + "\";";
        using SqliteDataReader reader = command.ExecuteReader();
        List<string> rows = [];
        while (reader.Read())
        {
            rows.Add(string.Join(" | ", Enumerable.Range(0, reader.FieldCount).Select(index => reader.IsDBNull(index)
                ? "NULL"
                : Convert.ToString(reader.GetValue(index), CultureInfo.InvariantCulture))));
        }

        rows.Sort(StringComparer.Ordinal);
        return [.. rows];
    }
}
