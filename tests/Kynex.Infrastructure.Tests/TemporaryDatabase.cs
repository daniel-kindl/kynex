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
        return CopyAsInterrupted(afterMainCopy: null);
    }

    internal TemporaryDatabase CopyAsInterrupted(Action? afterMainCopy)
    {
        if (!File.Exists(Path))
        {
            afterMainCopy?.Invoke();
            return new TemporaryDatabase();
        }

        // Hold a non-pooled read transaction across both copies so a parallel ClearAllPools
        // cannot close the last connection and checkpoint or remove the WAL between them.
        using SqliteConnection guard = OpenRaw();
        using SqliteTransaction snapshot = guard.BeginTransaction(deferred: true);
        using (SqliteCommand pin = guard.CreateCommand())
        {
            pin.Transaction = snapshot;
            pin.CommandText = "PRAGMA user_version;";
            _ = pin.ExecuteScalar();
        }

        TemporaryDatabase copy = new();
        try
        {
            File.Copy(Path, copy.Path);
            afterMainCopy?.Invoke();

            if (File.Exists(Path + "-wal"))
            {
                File.Copy(Path + "-wal", copy.Path + "-wal");
            }

            return copy;
        }
        catch
        {
            copy.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        ClearStorePool(Path);
        Directory.Delete(_folder, recursive: true);
    }

    internal static void ClearStorePool(string path)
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
}
