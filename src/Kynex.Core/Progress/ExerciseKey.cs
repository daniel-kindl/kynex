using System;
using System.Globalization;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>
/// The identity of an exercise across workouts: the catalog identifier of its snapshot, or its name for an activity from
/// schema 1, which has no identifier. A later rename of a custom exercise keeps its key.
/// </summary>
public sealed record ExerciseKey
{
    private ExerciseKey(string value)
    {
        Value = value;
    }

    /// <summary>Gets the text of the key.</summary>
    public string Value { get; }

    /// <summary>Gets the key of an exercise snapshot.</summary>
    /// <param name="exercise">The exercise snapshot.</param>
    /// <returns>The key.</returns>
    public static ExerciseKey Of(ExerciseSnapshot exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return new ExerciseKey(exercise.ExerciseId is { } id ? "id:" + id.ToString("D", CultureInfo.InvariantCulture) : "name:" + exercise.Name);
    }
}
