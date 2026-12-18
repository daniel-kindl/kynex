using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.Training;

/// <summary>
/// The exercises that Kynex ships. Each has a stable identifier and a stable key. Do not change or reuse an
/// identifier or a key: recorded history and favorites refer to them.
/// </summary>
public static class BuiltInExercises
{
    /// <summary>Gets the built-in exercises, in catalog order. The names are English. The UI shows the name from a string resource that the key selects.</summary>
    public static IReadOnlyList<ExerciseDefinition> All { get; } =
    [
        BuiltIn(0x01, "back-squat", "Back squat", MeasurementForm.WeightAndReps),
        BuiltIn(0x02, "front-squat", "Front squat", MeasurementForm.WeightAndReps),
        BuiltIn(0x03, "goblet-squat", "Goblet squat", MeasurementForm.WeightAndReps),
        BuiltIn(0x04, "bench-press", "Bench press", MeasurementForm.WeightAndReps),
        BuiltIn(0x05, "incline-dumbbell-press", "Incline dumbbell press", MeasurementForm.WeightAndReps),
        BuiltIn(0x06, "dumbbell-bench-press", "Dumbbell bench press", MeasurementForm.WeightAndReps),
        BuiltIn(0x07, "overhead-press", "Overhead press", MeasurementForm.WeightAndReps),
        BuiltIn(0x08, "dumbbell-shoulder-press", "Dumbbell shoulder press", MeasurementForm.WeightAndReps),
        BuiltIn(0x09, "deadlift", "Deadlift", MeasurementForm.WeightAndReps),
        BuiltIn(0x0a, "romanian-deadlift", "Romanian deadlift", MeasurementForm.WeightAndReps),
        BuiltIn(0x0b, "hip-thrust", "Hip thrust", MeasurementForm.WeightAndReps),
        BuiltIn(0x0c, "barbell-row", "Barbell row", MeasurementForm.WeightAndReps),
        BuiltIn(0x0d, "dumbbell-row", "Dumbbell row", MeasurementForm.WeightAndReps),
        BuiltIn(0x0e, "lat-pulldown", "Lat pulldown", MeasurementForm.WeightAndReps),
        BuiltIn(0x0f, "seated-cable-row", "Seated cable row", MeasurementForm.WeightAndReps),
        BuiltIn(0x10, "leg-press", "Leg press", MeasurementForm.WeightAndReps),
        BuiltIn(0x11, "leg-extension", "Leg extension", MeasurementForm.WeightAndReps),
        BuiltIn(0x12, "leg-curl", "Leg curl", MeasurementForm.WeightAndReps),
        BuiltIn(0x13, "calf-raise", "Calf raise", MeasurementForm.WeightAndReps),
        BuiltIn(0x14, "dumbbell-lunge", "Dumbbell lunge", MeasurementForm.WeightAndReps),
        BuiltIn(0x15, "lateral-raise", "Lateral raise", MeasurementForm.WeightAndReps),
        BuiltIn(0x16, "barbell-curl", "Barbell curl", MeasurementForm.WeightAndReps),
        BuiltIn(0x17, "dumbbell-curl", "Dumbbell curl", MeasurementForm.WeightAndReps),
        BuiltIn(0x18, "triceps-pushdown", "Triceps pushdown", MeasurementForm.WeightAndReps),
        BuiltIn(0x19, "pull-up", "Pull-up", MeasurementForm.Bodyweight),
        BuiltIn(0x1a, "chin-up", "Chin-up", MeasurementForm.Bodyweight),
        BuiltIn(0x1b, "push-up", "Push-up", MeasurementForm.Bodyweight),
        BuiltIn(0x1c, "dip", "Dip", MeasurementForm.Bodyweight),
        BuiltIn(0x1d, "inverted-row", "Inverted row", MeasurementForm.Bodyweight),
        BuiltIn(0x1e, "assisted-pull-up", "Assisted pull-up", MeasurementForm.AssistedReps),
        BuiltIn(0x1f, "assisted-dip", "Assisted dip", MeasurementForm.AssistedReps),
        BuiltIn(0x20, "hanging-leg-raise", "Hanging leg raise", MeasurementForm.Reps),
        BuiltIn(0x21, "crunch", "Crunch", MeasurementForm.Reps),
        BuiltIn(0x22, "plank", "Plank", MeasurementForm.Duration),
        BuiltIn(0x23, "dead-hang", "Dead hang", MeasurementForm.Duration),
        BuiltIn(0x24, "farmers-carry", "Farmer's carry", MeasurementForm.WeightAndDuration),
        BuiltIn(0x25, "neutral-grip-pull-up", "Neutral-grip pull-up", MeasurementForm.Bodyweight),
        BuiltIn(0x26, "wide-grip-pull-up", "Wide-grip pull-up", MeasurementForm.Bodyweight),
        BuiltIn(0x27, "muscle-up", "Muscle-up", MeasurementForm.Bodyweight),
        BuiltIn(0x28, "knee-push-up", "Knee push-up", MeasurementForm.Bodyweight),
        BuiltIn(0x29, "incline-push-up", "Incline push-up", MeasurementForm.Bodyweight),
        BuiltIn(0x2a, "decline-push-up", "Decline push-up", MeasurementForm.Bodyweight),
        BuiltIn(0x2b, "wide-push-up", "Wide push-up", MeasurementForm.Bodyweight),
        BuiltIn(0x2c, "diamond-push-up", "Diamond push-up", MeasurementForm.Bodyweight),
        BuiltIn(0x2d, "pike-push-up", "Pike push-up", MeasurementForm.Bodyweight),
        BuiltIn(0x2e, "archer-push-up", "Archer push-up", MeasurementForm.Bodyweight),
        BuiltIn(0x2f, "bodyweight-squat", "Bodyweight squat", MeasurementForm.Bodyweight),
        BuiltIn(0x30, "pistol-squat", "Pistol squat", MeasurementForm.Bodyweight),
        BuiltIn(0x31, "bulgarian-split-squat", "Bulgarian split squat", MeasurementForm.Bodyweight),
        BuiltIn(0x32, "glute-bridge", "Glute bridge", MeasurementForm.Bodyweight),
        BuiltIn(0x33, "hanging-knee-raise", "Hanging knee raise", MeasurementForm.Reps),
        BuiltIn(0x34, "l-sit", "L-sit", MeasurementForm.Duration),
        BuiltIn(0x35, "hollow-hold", "Hollow hold", MeasurementForm.Duration),
        BuiltIn(0x36, "side-plank", "Side plank", MeasurementForm.Duration),
    ];

    /// <summary>The built-in exercises by identifier. It comes after <see cref="All"/>, so that All is set when this initializer runs.</summary>
    private static readonly Dictionary<Guid, ExerciseDefinition> ById = All.ToDictionary(static exercise => exercise.Id);

    /// <summary>Returns the primary muscle groups for a built-in exercise key.</summary>
    /// <param name="key">The stable catalog key.</param>
    /// <returns>The primary groups, empty for an unknown key.</returns>
    public static IReadOnlyList<string> PrimaryMuscles(string key)
    {
        return key switch
        {
            "back-squat" => ["Quadriceps", "Glutes"],
            "front-squat" => ["Quadriceps"],
            "goblet-squat" => ["Quadriceps", "Glutes"],
            "bench-press" => ["Chest", "Triceps"],
            "incline-dumbbell-press" => ["Chest", "Shoulders"],
            "dumbbell-bench-press" => ["Chest", "Triceps"],
            "overhead-press" => ["Shoulders", "Triceps"],
            "dumbbell-shoulder-press" => ["Shoulders", "Triceps"],
            "deadlift" => ["Hamstrings", "Glutes", "Back"],
            "romanian-deadlift" => ["Hamstrings", "Glutes"],
            "hip-thrust" => ["Glutes"],
            "barbell-row" => ["Back"],
            "dumbbell-row" => ["Back"],
            "lat-pulldown" => ["Back"],
            "seated-cable-row" => ["Back"],
            "leg-press" => ["Quadriceps", "Glutes"],
            "leg-extension" => ["Quadriceps"],
            "leg-curl" => ["Hamstrings"],
            "calf-raise" => ["Calves"],
            "dumbbell-lunge" => ["Quadriceps", "Glutes"],
            "lateral-raise" => ["Shoulders"],
            "barbell-curl" => ["Biceps"],
            "dumbbell-curl" => ["Biceps"],
            "triceps-pushdown" => ["Triceps"],
            "pull-up" => ["Back"],
            "chin-up" => ["Back", "Biceps"],
            "push-up" => ["Chest", "Triceps"],
            "dip" => ["Chest", "Triceps"],
            "inverted-row" => ["Back"],
            "assisted-pull-up" => ["Back"],
            "assisted-dip" => ["Chest", "Triceps"],
            "hanging-leg-raise" => ["Core"],
            "crunch" => ["Core"],
            "plank" => ["Core"],
            "dead-hang" => ["Forearms"],
            "farmers-carry" => ["Forearms"],
            "neutral-grip-pull-up" => ["Back", "Biceps"],
            "wide-grip-pull-up" => ["Back"],
            "muscle-up" => ["Back", "Chest", "Triceps"],
            "knee-push-up" => ["Chest", "Triceps"],
            "incline-push-up" => ["Chest", "Triceps"],
            "decline-push-up" => ["Chest", "Shoulders"],
            "wide-push-up" => ["Chest"],
            "diamond-push-up" => ["Triceps", "Chest"],
            "pike-push-up" => ["Shoulders", "Triceps"],
            "archer-push-up" => ["Chest", "Triceps"],
            "bodyweight-squat" => ["Quadriceps", "Glutes"],
            "pistol-squat" => ["Quadriceps", "Glutes"],
            "bulgarian-split-squat" => ["Quadriceps", "Glutes"],
            "glute-bridge" => ["Glutes"],
            "hanging-knee-raise" => ["Core"],
            "l-sit" => ["Core"],
            "hollow-hold" => ["Core"],
            "side-plank" => ["Core"],
            _ => [],
        };
    }

    /// <summary>Finds a built-in exercise.</summary>
    /// <param name="exerciseId">The exercise identifier.</param>
    /// <returns>The built-in exercise, or null when no built-in exercise has the identifier.</returns>
    public static ExerciseDefinition? Find(Guid exerciseId)
    {
        return ById.GetValueOrDefault(exerciseId);
    }

    /// <summary>Creates a built-in exercise. The identifier is 6b796e78-0000-8000-8000-0000000000NN, with NN the number in hexadecimal.</summary>
    /// <param name="number">The fixed number of the exercise.</param>
    /// <param name="key">The stable key.</param>
    /// <param name="name">The English name.</param>
    /// <param name="form">The measurement form.</param>
    /// <returns>The exercise.</returns>
    private static ExerciseDefinition BuiltIn(byte number, string key, string name, MeasurementForm form)
    {
        return new ExerciseDefinition(new Guid(0x6b796e78, 0x0000, 0x8000, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, number), name, form, key, IsArchived: false);
    }
}
