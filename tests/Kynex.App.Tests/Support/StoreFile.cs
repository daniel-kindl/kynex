using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kynex.App.Tests.Support;

/// <summary>
/// Each row of each table of the store file of a test workspace, as text. A test compares the rows from before an
/// action with the rows from after it, to prove that the action changed nothing.
/// </summary>
internal static class StoreFile
{
    private static readonly Lazy<byte[]> s_blankDatabase = new(CreateBlankDatabase);

    /// <summary>Writes a pre-migrated blank store file, so tests avoid running every migration on each workspace.</summary>
    /// <param name="path">The destination store path.</param>
    public static void WriteBlank(string path)
    {
        File.WriteAllBytes(path, s_blankDatabase.Value);
    }

    /// <summary>Clears the SQLite connection pool for one store file without evicting pools of parallel tests.</summary>
    /// <param name="path">The store path.</param>
    public static void ClearPool(string path)
    {
        using SqliteConnection connection = new(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            DefaultTimeout = 30,
        }.ToString());
        SqliteConnection.ClearPool(connection);
    }

    private static byte[] CreateBlankDatabase()
    {
        string folder = Directory.CreateTempSubdirectory("kynex-app-template-").FullName;
        try
        {
            string path = Path.Combine(folder, "kynex.db");
            _ = SqliteWorkoutStore.Open(path, NullLogger<SqliteWorkoutStore>.Instance);
            ClearPool(path);
            using (SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
            {
                connection.Open();
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "PRAGMA journal_mode = DELETE;";
                _ = command.ExecuteNonQuery();
            }

            return File.ReadAllBytes(path);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
    /// <summary>Reads each row of each table, as "table: value | value", in sorted order.</summary>
    /// <param name="path">The path of the store file.</param>
    /// <returns>The rows.</returns>
    public static string[] ReadRows(string path)
    {
        using SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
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

        return [.. tables.SelectMany(table => ReadTable(connection, table)).Order(StringComparer.Ordinal)];
    }

    /// <summary>Clears the stored UTC offset of each workout, as a store from before the offset column has.</summary>
    /// <param name="path">The path of the store file.</param>
    public static void ClearOffsets(string path)
    {
        using SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE workout_session SET utc_offset_minutes = NULL;";
        _ = command.ExecuteNonQuery();
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "The table name comes from sqlite_schema of a test store.")]
    private static List<string> ReadTable(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM \"" + table + "\";";
        using SqliteDataReader reader = command.ExecuteReader();
        List<string> rows = [];
        while (reader.Read())
        {
            rows.Add(table + ": " + string.Join(" | ", Enumerable.Range(0, reader.FieldCount).Select(index => reader.IsDBNull(index)
                ? "NULL"
                : Convert.ToString(reader.GetValue(index), CultureInfo.InvariantCulture))));
        }

        return rows;
    }
}
