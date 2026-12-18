using System;
using System.Linq;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class BuiltInExercisesTests
{
    [Fact]
    public void TheCatalogShipsTheApprovedExercisesInTheirForms()
    {
        (string Name, MeasurementForm Form)[] approved =
        [
            ("Back squat", MeasurementForm.WeightAndReps),
            ("Front squat", MeasurementForm.WeightAndReps),
            ("Goblet squat", MeasurementForm.WeightAndReps),
            ("Bench press", MeasurementForm.WeightAndReps),
            ("Incline dumbbell press", MeasurementForm.WeightAndReps),
            ("Dumbbell bench press", MeasurementForm.WeightAndReps),
            ("Overhead press", MeasurementForm.WeightAndReps),
            ("Dumbbell shoulder press", MeasurementForm.WeightAndReps),
            ("Deadlift", MeasurementForm.WeightAndReps),
            ("Romanian deadlift", MeasurementForm.WeightAndReps),
            ("Hip thrust", MeasurementForm.WeightAndReps),
            ("Barbell row", MeasurementForm.WeightAndReps),
            ("Dumbbell row", MeasurementForm.WeightAndReps),
            ("Lat pulldown", MeasurementForm.WeightAndReps),
            ("Seated cable row", MeasurementForm.WeightAndReps),
            ("Leg press", MeasurementForm.WeightAndReps),
            ("Leg extension", MeasurementForm.WeightAndReps),
            ("Leg curl", MeasurementForm.WeightAndReps),
            ("Calf raise", MeasurementForm.WeightAndReps),
            ("Dumbbell lunge", MeasurementForm.WeightAndReps),
            ("Lateral raise", MeasurementForm.WeightAndReps),
            ("Barbell curl", MeasurementForm.WeightAndReps),
            ("Dumbbell curl", MeasurementForm.WeightAndReps),
            ("Triceps pushdown", MeasurementForm.WeightAndReps),
            ("Pull-up", MeasurementForm.Bodyweight),
            ("Chin-up", MeasurementForm.Bodyweight),
            ("Push-up", MeasurementForm.Bodyweight),
            ("Dip", MeasurementForm.Bodyweight),
            ("Inverted row", MeasurementForm.Bodyweight),
            ("Assisted pull-up", MeasurementForm.AssistedReps),
            ("Assisted dip", MeasurementForm.AssistedReps),
            ("Hanging leg raise", MeasurementForm.Reps),
            ("Crunch", MeasurementForm.Reps),
            ("Plank", MeasurementForm.Duration),
            ("Dead hang", MeasurementForm.Duration),
            ("Farmer's carry", MeasurementForm.WeightAndDuration),
            ("Neutral-grip pull-up", MeasurementForm.Bodyweight),
            ("Wide-grip pull-up", MeasurementForm.Bodyweight),
            ("Muscle-up", MeasurementForm.Bodyweight),
            ("Knee push-up", MeasurementForm.Bodyweight),
            ("Incline push-up", MeasurementForm.Bodyweight),
            ("Decline push-up", MeasurementForm.Bodyweight),
            ("Wide push-up", MeasurementForm.Bodyweight),
            ("Diamond push-up", MeasurementForm.Bodyweight),
            ("Pike push-up", MeasurementForm.Bodyweight),
            ("Archer push-up", MeasurementForm.Bodyweight),
            ("Bodyweight squat", MeasurementForm.Bodyweight),
            ("Pistol squat", MeasurementForm.Bodyweight),
            ("Bulgarian split squat", MeasurementForm.Bodyweight),
            ("Glute bridge", MeasurementForm.Bodyweight),
            ("Hanging knee raise", MeasurementForm.Reps),
            ("L-sit", MeasurementForm.Duration),
            ("Hollow hold", MeasurementForm.Duration),
            ("Side plank", MeasurementForm.Duration),
        ];

        Assert.Equal(approved, BuiltInExercises.All.Select(static exercise => (exercise.Name, exercise.Form)));
    }

    [Fact]
    public void EachBuiltInExerciseHasAUniqueIdentifierKeyAndName()
    {
        Assert.Equal(BuiltInExercises.All.Count, BuiltInExercises.All.Select(static exercise => exercise.Id).Distinct().Count());
        Assert.Equal(BuiltInExercises.All.Count, BuiltInExercises.All.Select(static exercise => exercise.BuiltInKey).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(BuiltInExercises.All.Count, BuiltInExercises.All.Select(static exercise => exercise.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void EachBuiltInExerciseIsActiveAndMarkedAsBuiltIn()
    {
        Assert.All(BuiltInExercises.All, static exercise =>
        {
            Assert.True(exercise.IsBuiltIn);
            Assert.False(string.IsNullOrWhiteSpace(exercise.BuiltInKey));
            Assert.False(exercise.IsArchived);
        });
    }

    [Fact]
    public void ABuiltInExerciseKeepsItsIdentifierAndKey()
    {
        ExerciseDefinition squat = BuiltInExercises.All[0];
        ExerciseDefinition carry = BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "farmers-carry", StringComparison.Ordinal));
        ExerciseDefinition sidePlank = BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "side-plank", StringComparison.Ordinal));

        Assert.Equal(new Guid(0x6b796e78, 0x0000, 0x8000, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01), squat.Id);
        Assert.Equal("back-squat", squat.BuiltInKey);
        Assert.Equal(new Guid(0x6b796e78, 0x0000, 0x8000, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x24), carry.Id);
        Assert.Equal("farmers-carry", carry.BuiltInKey);
        Assert.Equal(new Guid(0x6b796e78, 0x0000, 0x8000, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x36), sidePlank.Id);
    }

    [Fact]
    public void TheCatalogFindsABuiltInExerciseByIdentifier()
    {
        ExerciseDefinition plank = BuiltInExercises.All.Single(static exercise => string.Equals(exercise.Name, "Plank", StringComparison.Ordinal));

        Assert.Same(plank, BuiltInExercises.Find(plank.Id));
        Assert.Null(BuiltInExercises.Find(Guid.NewGuid()));
    }
}
