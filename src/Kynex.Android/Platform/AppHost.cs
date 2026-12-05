using System;
using System.IO;
using Kynex.App;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;

namespace Kynex.Android.Platform;

/// <summary>
/// The composition root: one store in the app files folder and one monotonic clock per process. The clock counts the
/// time that the device sleeps, so a rest or a workout time stays right on a locked phone.
/// </summary>
internal static class AppHost
{
    private static readonly Lazy<AppServices> s_services = new(Create);

    /// <summary>Gets the services of the process.</summary>
    public static AppServices Services => s_services.Value;

    /// <summary>Gets the clock of the process.</summary>
    public static MonotonicClock Clock { get; } = new(new BootTimeProvider());

    private static AppServices Create()
    {
        string folder = global::Android.App.Application.Context.FilesDir?.AbsolutePath ?? throw new InvalidOperationException("The app files folder is not available.");
        SqliteWorkoutStore store = SqliteWorkoutStore.Open(Path.Combine(folder, "kynex.db"), new AndroidLogger<SqliteWorkoutStore>());
        return new AppServices(
            new WorkoutSessionCommands(store, Clock),
            new RoutineCommands(store),
            new ExerciseCatalogCommands(store),
            new TrainingSettingsCommands(store),
            Clock);
    }
}
