using System;
using System.Collections.Generic;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>
/// The muscle groups of each built-in exercise, by built-in key. Only an app update changes them, so a recorded workout
/// and its analytics agree. A custom exercise lists no muscle group.
/// </summary>
public static class MuscleGroups
{
    private static readonly Dictionary<string, MuscleTargets> s_builtIn = new(StringComparer.Ordinal)
    {
        ["back-squat"] = Of([MuscleGroup.Quadriceps, MuscleGroup.Glutes], [MuscleGroup.Hamstrings, MuscleGroup.Core]),
        ["front-squat"] = Of([MuscleGroup.Quadriceps], [MuscleGroup.Glutes, MuscleGroup.Core]),
        ["goblet-squat"] = Of([MuscleGroup.Quadriceps, MuscleGroup.Glutes], [MuscleGroup.Core]),
        ["bench-press"] = Of([MuscleGroup.Chest, MuscleGroup.Triceps], [MuscleGroup.Shoulders]),
        ["incline-dumbbell-press"] = Of([MuscleGroup.Chest, MuscleGroup.Shoulders], [MuscleGroup.Triceps]),
        ["dumbbell-bench-press"] = Of([MuscleGroup.Chest, MuscleGroup.Triceps], [MuscleGroup.Shoulders]),
        ["overhead-press"] = Of([MuscleGroup.Shoulders, MuscleGroup.Triceps], [MuscleGroup.Core]),
        ["dumbbell-shoulder-press"] = Of([MuscleGroup.Shoulders, MuscleGroup.Triceps], []),
        ["deadlift"] = Of([MuscleGroup.Hamstrings, MuscleGroup.Glutes, MuscleGroup.Back], [MuscleGroup.Quadriceps, MuscleGroup.Forearms]),
        ["romanian-deadlift"] = Of([MuscleGroup.Hamstrings, MuscleGroup.Glutes], [MuscleGroup.Back]),
        ["hip-thrust"] = Of([MuscleGroup.Glutes], [MuscleGroup.Hamstrings]),
        ["barbell-row"] = Of([MuscleGroup.Back], [MuscleGroup.Biceps, MuscleGroup.Shoulders]),
        ["dumbbell-row"] = Of([MuscleGroup.Back], [MuscleGroup.Biceps]),
        ["lat-pulldown"] = Of([MuscleGroup.Back], [MuscleGroup.Biceps]),
        ["seated-cable-row"] = Of([MuscleGroup.Back], [MuscleGroup.Biceps]),
        ["leg-press"] = Of([MuscleGroup.Quadriceps, MuscleGroup.Glutes], [MuscleGroup.Hamstrings]),
        ["leg-extension"] = Of([MuscleGroup.Quadriceps], []),
        ["leg-curl"] = Of([MuscleGroup.Hamstrings], []),
        ["calf-raise"] = Of([MuscleGroup.Calves], []),
        ["dumbbell-lunge"] = Of([MuscleGroup.Quadriceps, MuscleGroup.Glutes], [MuscleGroup.Hamstrings]),
        ["lateral-raise"] = Of([MuscleGroup.Shoulders], []),
        ["barbell-curl"] = Of([MuscleGroup.Biceps], [MuscleGroup.Forearms]),
        ["dumbbell-curl"] = Of([MuscleGroup.Biceps], [MuscleGroup.Forearms]),
        ["triceps-pushdown"] = Of([MuscleGroup.Triceps], []),
        ["pull-up"] = Of([MuscleGroup.Back], [MuscleGroup.Biceps]),
        ["chin-up"] = Of([MuscleGroup.Back, MuscleGroup.Biceps], []),
        ["push-up"] = Of([MuscleGroup.Chest, MuscleGroup.Triceps], [MuscleGroup.Shoulders, MuscleGroup.Core]),
        ["dip"] = Of([MuscleGroup.Chest, MuscleGroup.Triceps], [MuscleGroup.Shoulders]),
        ["inverted-row"] = Of([MuscleGroup.Back], [MuscleGroup.Biceps]),
        ["assisted-pull-up"] = Of([MuscleGroup.Back], [MuscleGroup.Biceps]),
        ["assisted-dip"] = Of([MuscleGroup.Chest, MuscleGroup.Triceps], [MuscleGroup.Shoulders]),
        ["hanging-leg-raise"] = Of([MuscleGroup.Core], []),
        ["crunch"] = Of([MuscleGroup.Core], []),
        ["plank"] = Of([MuscleGroup.Core], []),
        ["dead-hang"] = Of([MuscleGroup.Forearms], [MuscleGroup.Back]),
        ["farmers-carry"] = Of([MuscleGroup.Forearms], [MuscleGroup.Core]),
    };

    /// <summary>Gets the muscle groups of an exercise.</summary>
    /// <param name="exercise">The exercise snapshot of an activity.</param>
    /// <returns>The groups of a built-in exercise, or <see cref="MuscleTargets.None"/> for a custom exercise.</returns>
    public static MuscleTargets For(ExerciseSnapshot exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return exercise.BuiltInKey is { } key ? s_builtIn.GetValueOrDefault(key, MuscleTargets.None) : MuscleTargets.None;
    }

    private static MuscleTargets Of(MuscleGroup[] primary, MuscleGroup[] secondary)
    {
        return new MuscleTargets(primary, secondary);
    }
}
