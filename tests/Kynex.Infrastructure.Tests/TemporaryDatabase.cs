using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Tests;

/// <summary>A database file in its own temporary folder. Dispose removes the folder.</summary>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "The tests pass only constant SQL text to inspect and prepare a test database.")]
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

    public long Scalar(string sql)
    {
        using SqliteConnection connection = OpenRaw();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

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
