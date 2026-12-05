using System;
using Kynex.Core.Training;

namespace Kynex.App;

/// <summary>
/// The commands that the screens use. The Android host creates one instance per process with the store and the
/// process clock. The recording service uses the same commands.
/// </summary>
/// <param name="sessions">The workout session commands.</param>
/// <param name="routines">The routine commands.</param>
/// <param name="catalog">The exercise catalog commands.</param>
/// <param name="settings">The training settings commands.</param>
/// <param name="clock">The process clock: a <see cref="MonotonicClock"/> in the app.</param>
public sealed class AppServices(
    WorkoutSessionCommands sessions,
    RoutineCommands routines,
    ExerciseCatalogCommands catalog,
    TrainingSettingsCommands settings,
    TimeProvider clock)
{
    /// <summary>Gets the workout session commands.</summary>
    public WorkoutSessionCommands Sessions { get; } = sessions ?? throw new ArgumentNullException(nameof(sessions));

    /// <summary>Gets the routine commands.</summary>
    public RoutineCommands Routines { get; } = routines ?? throw new ArgumentNullException(nameof(routines));

    /// <summary>Gets the exercise catalog commands.</summary>
    public ExerciseCatalogCommands Catalog { get; } = catalog ?? throw new ArgumentNullException(nameof(catalog));

    /// <summary>Gets the training settings commands.</summary>
    public TrainingSettingsCommands Settings { get; } = settings ?? throw new ArgumentNullException(nameof(settings));

    /// <summary>Gets the process clock.</summary>
    public TimeProvider Clock { get; } = clock ?? throw new ArgumentNullException(nameof(clock));
}
