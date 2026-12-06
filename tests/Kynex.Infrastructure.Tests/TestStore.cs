using System;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;

namespace Kynex.Infrastructure.Tests;

/// <summary>Opens the commands of a test store. Each call opens the store again, as a new process does.</summary>
/// <param name="database">The test database.</param>
/// <param name="logger">The logger of the store.</param>
/// <param name="clock">The clock of the session commands.</param>
internal sealed class TestStore(TemporaryDatabase database, CollectingLogger<SqliteWorkoutStore> logger, TimeProvider clock)
{
    public SqliteWorkoutStore Open()
    {
        return SqliteWorkoutStore.Open(database.Path, logger);
    }

    public WorkoutSessionCommands Sessions()
    {
        return new WorkoutSessionCommands(Open(), clock);
    }

    public RoutineCommands Routines()
    {
        return new RoutineCommands(Open());
    }

    public ScheduleCommands Schedule()
    {
        return new ScheduleCommands(Open(), clock);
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
