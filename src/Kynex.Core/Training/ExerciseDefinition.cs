using System;

namespace Kynex.Core.Training;

/// <summary>An exercise in the catalog: a built-in exercise or a custom exercise of the user.</summary>
/// <param name="Id">The stable identifier of the exercise.</param>
/// <param name="Name">The name of the exercise.</param>
/// <param name="Form">The measurement form of each set of the exercise.</param>
/// <param name="BuiltInKey">The stable key of a built-in exercise, or null for a custom exercise.</param>
/// <param name="IsArchived">True when the user archived the custom exercise. Kynex keeps it for history and backup.</param>
public sealed record ExerciseDefinition(Guid Id, string Name, MeasurementForm Form, string? BuiltInKey, bool IsArchived)
{
    /// <summary>Gets a value indicating whether Kynex ships the exercise. Only an app update changes a built-in exercise.</summary>
    public bool IsBuiltIn => BuiltInKey is not null;
}
