using System;
using System.Collections.Generic;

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

    /// <summary>Reads every custom exercise, archived ones included.</summary>
    /// <returns>The custom exercises.</returns>
    IReadOnlyList<ExerciseDefinition> ReadCustomExercises();

    /// <summary>Reads the identifiers of the favorite exercises, built-in and custom.</summary>
    /// <returns>The identifiers.</returns>
    IReadOnlySet<Guid> ReadFavoriteExerciseIds();

    /// <summary>Marks or unmarks an exercise as a favorite in this transaction.</summary>
    /// <param name="exerciseId">The exercise identifier.</param>
    /// <param name="isFavorite">True to mark the exercise, false to unmark it.</param>
    void SetFavorite(Guid exerciseId, bool isFavorite);

    /// <summary>
    /// Reads the exercises of the activities in sessions that were not discarded, without duplicates. The newest
    /// session comes first, and in a session the later activity comes first.
    /// </summary>
    /// <returns>The exercise identifiers.</returns>
    IReadOnlyList<Guid> ReadRecentExerciseIds();
}
