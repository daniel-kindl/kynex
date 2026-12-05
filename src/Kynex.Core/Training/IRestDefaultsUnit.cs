using System;

namespace Kynex.Core.Training;

/// <summary>Reads and writes the rest defaults inside the transaction of a unit.</summary>
public interface IRestDefaultsUnit
{
    /// <summary>Reads the rest override of an exercise.</summary>
    /// <param name="exerciseId">The built-in or custom exercise.</param>
    /// <returns>The override, or null when the exercise has none.</returns>
    TimeSpan? FindExerciseRest(Guid exerciseId);

    /// <summary>Writes or removes the rest override of an exercise.</summary>
    /// <param name="exerciseId">The built-in or custom exercise.</param>
    /// <param name="rest">The override, or null to remove it.</param>
    void SaveExerciseRest(Guid exerciseId, TimeSpan? rest);

    /// <summary>Reads the global rest default that the user set.</summary>
    /// <returns>The global default, or null when the user did not set one.</returns>
    TimeSpan? FindGlobalRest();

    /// <summary>Writes the global rest default.</summary>
    /// <param name="rest">The global default.</param>
    void SaveGlobalRest(TimeSpan rest);
}
