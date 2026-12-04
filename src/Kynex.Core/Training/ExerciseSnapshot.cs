using System;

namespace Kynex.Core.Training;

/// <summary>
/// The exercise as it was when the user added it to a session. History reads the snapshot, not the catalog,
/// so a later change of the catalog does not change recorded workouts.
/// </summary>
public sealed record ExerciseSnapshot
{
    /// <summary>Creates a snapshot.</summary>
    /// <param name="exerciseId">The identifier of the catalog exercise, or null for an activity from schema 1.</param>
    /// <param name="builtInKey">The key of a built-in exercise, or null for a custom exercise.</param>
    /// <param name="name">The name that the user saw.</param>
    /// <param name="form">The measurement form of each set.</param>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The form is not defined.</exception>
    public ExerciseSnapshot(Guid? exerciseId, string? builtInKey, string name, MeasurementForm form)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(form))
        {
            throw new ArgumentOutOfRangeException(nameof(form), form, "The measurement form is not defined.");
        }

        ExerciseId = exerciseId;
        BuiltInKey = builtInKey;
        Name = name;
        Form = form;
    }

    /// <summary>Gets the identifier of the catalog exercise, or null for an activity from schema 1.</summary>
    public Guid? ExerciseId { get; }

    /// <summary>Gets the key of a built-in exercise, or null for a custom exercise. A later version can translate the name with it.</summary>
    public string? BuiltInKey { get; }

    /// <summary>Gets the name that the user saw.</summary>
    public string Name { get; }

    /// <summary>Gets the measurement form of each set.</summary>
    public MeasurementForm Form { get; }

    /// <summary>Takes a snapshot of a catalog exercise.</summary>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The snapshot.</returns>
    public static ExerciseSnapshot Of(ExerciseDefinition exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return new ExerciseSnapshot(exercise.Id, exercise.BuiltInKey, exercise.Name, exercise.Form);
    }
}
