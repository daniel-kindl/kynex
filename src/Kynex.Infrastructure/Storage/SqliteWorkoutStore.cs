using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// The SQLite store of workout sessions. SQLite is the local authority for Kynex-owned data (R-029).
/// </summary>
public sealed class SqliteWorkoutStore : IWorkoutSessionRepository
{
    private const string MIGRATE = "migrate";
    private const string READ = "read";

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

    /// <inheritdoc/>
    public Task<TResult> UpdateAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentNullException.ThrowIfNull(work);
        return Task.Run(() => Run(operation, deferred: false, work), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<WorkoutSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return Task.Run(() => Run(READ, deferred: true, unit => unit.Find(sessionId)), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<WorkoutSession?> FindOpenAsync(CancellationToken cancellationToken)
    {
        return Task.Run(() => Run(READ, deferred: true, static unit => unit.FindOpen()), cancellationToken);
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

    /// <summary>
    /// Runs work in one transaction. A write uses BEGIN IMMEDIATE, so writers run one at a time.
    /// This is the boundary that reports a terminal store failure, once.
    /// </summary>
    /// <typeparam name="TResult">The result type of the work.</typeparam>
    /// <param name="operation">The operation name for the failure report.</param>
    /// <param name="deferred">True for a read; false for a write.</param>
    /// <param name="work">The work.</param>
    /// <returns>The result of the work.</returns>
    /// <exception cref="WorkoutStoreException">SQLite failed. The transaction did not commit.</exception>
    private TResult Run<TResult>(string operation, bool deferred, Func<IWorkoutSessionUnit, TResult> work)
    {
        try
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteTransaction transaction = connection.BeginTransaction(deferred);
            TResult result = work(new SqliteSessionUnit(connection, transaction));
            transaction.Commit();
            return result;
        }
        catch (SqliteException exception)
        {
            StoreLog.OperationFailed(_logger, operation, StoreLog.Outcome(exception));
            throw new WorkoutStoreException("The workout store could not complete the operation " + operation + ".", exception);
        }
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
