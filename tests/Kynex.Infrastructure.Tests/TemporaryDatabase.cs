using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Tests;

/// <summary>A database file in its own temporary folder. Dispose removes the folder.</summary>
internal sealed class TemporaryDatabase : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("kynex-store-").FullName;

    public TemporaryDatabase()
    {
        Path = System.IO.Path.Combine(_folder, "kynex.db");
    }

    public string Path { get; }

    public SqliteConnection OpenRaw()
    {
        SqliteConnection connection = new($"Data Source={Path};Pooling=False");
        connection.Open();
        return connection;
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Only test code calls this method, with SQL that the test wrote, to inspect or prepare a test database.")]
    public long Scalar(string sql)
    {
        using SqliteConnection connection = OpenRaw();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Gives each row of the tables as text, so that a test can compare the rows before and after a command.</summary>
    /// <param name="tables">The names of the tables.</param>
    /// <returns>The rows of the tables, each table in the order of its rows.</returns>
    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Only test code calls this method, with table names that the test wrote, to inspect a test database.")]
    public string Dump(params string[] tables)
    {
        StringBuilder dump = new();
        using SqliteConnection connection = OpenRaw();
        foreach (string table in tables)
        {
            _ = dump.Append(table).Append(':').Append('\n');
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM " + table + " ORDER BY rowid";
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                for (int column = 0; column < reader.FieldCount; column++)
                {
                    _ = dump.Append(Convert.ToString(reader.GetValue(column), System.Globalization.CultureInfo.InvariantCulture)).Append('|');
                }

                _ = dump.Append('\n');
            }
        }

        return dump.ToString();
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Only test code calls this method, with SQL that the test wrote, to inspect or prepare a test database.")]
    public void Execute(string sql)
    {
        using SqliteConnection connection = OpenRaw();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        _ = command.ExecuteNonQuery();
    }

    /// <summary>
    /// Copies the database file and its write-ahead log as they are on disk now, while the store is still open.
    /// The copy is the state that a process kill or a power loss at this moment leaves.
    /// </summary>
    public TemporaryDatabase CopyAsInterrupted()
    {
        TemporaryDatabase copy = new();
        foreach (string suffix in new[] { string.Empty, "-wal" })
        {
            if (File.Exists(Path + suffix))
            {
                File.Copy(Path + suffix, copy.Path + suffix);
            }
        }

        return copy;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}
