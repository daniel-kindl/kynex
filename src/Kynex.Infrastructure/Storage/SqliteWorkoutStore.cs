using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// The SQLite store of workout sessions. SQLite is the local authority for Kynex-owned data (R-029).
/// </summary>
public sealed class SqliteWorkoutStore
{
    private const string MIGRATE = "migrate";

    private readonly string _connectionString;
    private readonly ILogger _logger;

    private SqliteWorkoutStore(string connectionString, ILogger logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    /// <summary>Opens the store and moves its schema to the current version.</summary>
    /// <param name="databasePath">The path of the database file. The open creates the file when it does not exist.</param>
    /// <param name="logger">The logger for terminal store failures.</param>
    /// <returns>The open store.</returns>
    /// <exception cref="StoreMigrationException">The schema could not move to the current version. The file did not change.</exception>
    public static SqliteWorkoutStore Open(string databasePath, ILogger<SqliteWorkoutStore> logger)
    {
        return Open(databasePath, logger, StoreSchema.Migrations);
    }

    internal static SqliteWorkoutStore Open(string databasePath, ILogger logger, IReadOnlyList<StoreMigration> migrations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(migrations);

        string connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
        }.ToString();
        SqliteWorkoutStore store = new(connectionString, logger);
        using SqliteConnection connection = store.OpenConnection();
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA journal_mode = WAL;";
            _ = command.ExecuteNonQuery();
        }

        store.Migrate(connection, migrations);
        return store;
    }

    /// <summary>Opens a connection. A commit returns only after SQLite wrote it durably.</summary>
    internal SqliteConnection OpenConnection()
    {
        SqliteConnection connection = new(_connectionString);
        try
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA synchronous = FULL;";
            _ = command.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "A migration runs the SQL of an embedded schema step, which has no user input. SQLite cannot bind a parameter in a PRAGMA.")]
    private static void ExecuteSchemaStep(SqliteConnection connection, SqliteTransaction transaction, StoreMigration migration)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = migration.Sql;
        _ = command.ExecuteNonQuery();
        command.CommandText = string.Create(CultureInfo.InvariantCulture, $"PRAGMA user_version = {migration.Version};");
        _ = command.ExecuteNonQuery();
    }

    private static long ReadSchemaVersion(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private void Migrate(SqliteConnection connection, IReadOnlyList<StoreMigration> migrations)
    {
        long current = ReadSchemaVersion(connection);
        long target = migrations.Count == 0 ? 0 : migrations[^1].Version;
        if (current > target)
        {
            StoreLog.OperationFailed(_logger, MIGRATE, "unsupported schema version");
            throw new StoreMigrationException(current, target, innerException: null);
        }

        foreach (StoreMigration migration in migrations)
        {
            if (migration.Version <= current)
            {
                continue;
            }

            try
            {
                using SqliteTransaction transaction = connection.BeginTransaction();
                ExecuteSchemaStep(connection, transaction, migration);
                transaction.Commit();
            }
            catch (SqliteException exception)
            {
                StoreLog.OperationFailed(_logger, MIGRATE, StoreLog.Outcome(exception));
                throw new StoreMigrationException(current, migration.Version, exception);
            }

            current = migration.Version;
        }
    }
}
