using System;
using System.IO;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kynex.Infrastructure.Tests;

/// <summary>Opens the commands of a test store. Each call opens the store again, as a new process does.</summary>
/// <param name="database">The test database.</param>
/// <param name="logger">The logger of the store.</param>
/// <param name="clock">The clock of the session commands.</param>
internal sealed class TestStore(TemporaryDatabase database, CollectingLogger<SqliteWorkoutStore> logger, TimeProvider clock)
{
    private static readonly Lazy<byte[]> s_blankDatabase = new(CreateBlankDatabase);

    public SqliteWorkoutStore Open()
    {
        if (!File.Exists(database.Path))
        {
            File.WriteAllBytes(database.Path, s_blankDatabase.Value);
        }

        return SqliteWorkoutStore.Open(database.Path, logger);
    }

    private static byte[] CreateBlankDatabase()
    {
        string folder = Directory.CreateTempSubdirectory("kynex-store-template-").FullName;
        try
        {
            string path = Path.Combine(folder, "kynex.db");
            _ = SqliteWorkoutStore.Open(path, NullLogger<SqliteWorkoutStore>.Instance);
            TemporaryDatabase.ClearStorePool(path);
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

    public WorkoutSessionCommands Sessions()
    {
        return new WorkoutSessionCommands(Open(), clock);
    }

    public RoutineCommands Routines()
    {
        return new RoutineCommands(Open());
    }

    public TrainingSettingsCommands Settings()
    {
        return new TrainingSettingsCommands(Open());
    }

    public ExerciseCatalogCommands Catalog()
    {
        return new ExerciseCatalogCommands(Open());
    }
}
