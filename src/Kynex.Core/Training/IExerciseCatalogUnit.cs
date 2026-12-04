using System;

namespace Kynex.Core.Training;

/// <summary>The custom exercises inside one store transaction. Built-in exercises are in <see cref="BuiltInExercises"/>.</summary>
public interface IExerciseCatalogUnit
{
    /// <summary>Finds a custom exercise.</summary>
    /// <param name="exerciseId">The exercise identifier.</param>
    /// <returns>The custom exercise, or null when the store has no such custom exercise.</returns>
    ExerciseDefinition? FindCustomExercise(Guid exerciseId);

    /// <summary>Writes a custom exercise in this transaction.</summary>
    /// <param name="exercise">The custom exercise.</param>
    void SaveCustomExercise(ExerciseDefinition exercise);
}
