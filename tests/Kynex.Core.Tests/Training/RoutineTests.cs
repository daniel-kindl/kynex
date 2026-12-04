using System;
using System.IO;
using System.Linq;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class RoutineTests
{
    [Fact]
    public void ANewRoutineHasItsNameAndNoActivities()
    {
        Guid id = Guid.NewGuid();

        Routine routine = Routine.Create(id, "Push day");

        Assert.Equal(id, routine.Id);
        Assert.Equal("Push day", routine.Name);
        Assert.Empty(routine.Activities);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ARoutineWithoutANameIsRefused(string name)
    {
        _ = Assert.Throws<ArgumentException>(() => Routine.Create(Guid.NewGuid(), name));
    }

    [Fact]
    public void ARenamedRoutineHasTheNewName()
    {
        Routine routine = Routine.Create(Guid.NewGuid(), "Push day");

        routine.Rename("Upper body");

        Assert.Equal("Upper body", routine.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ARenameWithoutANameIsRefusedAndKeepsTheOldName(string name)
    {
        Routine routine = Routine.Create(Guid.NewGuid(), "Push day");

        _ = Assert.Throws<ArgumentException>(() => routine.Rename(name));
        Assert.Equal("Push day", routine.Name);
    }

    [Fact]
    public void AnAddedActivityKeepsASnapshotOfTheExerciseAndHasNoTargets()
    {
        Routine routine = Routine.Create(Guid.NewGuid(), "Push day");
        ExerciseDefinition exercise = Exercises.Custom("Bench press", MeasurementForm.WeightAndReps);
        Guid activityId = Guid.NewGuid();

        RoutineChange change = routine.AddActivity(activityId, exercise);

        Assert.Equal(RoutineChange.Applied, change);
        RoutineActivity activity = Assert.Single(routine.Activities);
        Assert.Equal(activityId, activity.Id);
        Assert.Equal(ExerciseSnapshot.Of(exercise), activity.Exercise);
        Assert.Empty(activity.Targets);
    }

    [Fact]
    public void AnActivityWithTargetsKeepsTheSnapshotAndTargets()
    {
        Routine routine = Routine.Create(Guid.NewGuid(), "Push day");
        ExerciseSnapshot exercise = Exercises.Snapshot("Bench press", MeasurementForm.WeightAndReps);

        RoutineChange change = routine.AddActivity(Guid.NewGuid(), exercise, [Measurements.Lift(80m, 8)]);

        Assert.Equal(RoutineChange.Applied, change);
        RoutineActivity activity = Assert.Single(routine.Activities);
        Assert.Equal(exercise, activity.Exercise);
        Assert.Equal([Measurements.Lift(80m, 8)], activity.Targets);
    }

    [Fact]
    public void AnActivityWithTargetsWithATargetInAnotherFormIsRejected()
    {
        Routine routine = Routine.Create(Guid.NewGuid(), "Push day");
        SetMeasurement reps = Measurements.Of(MeasurementForm.Reps, kilograms: null, repetitions: 10, seconds: null);

        RoutineChange change = routine.AddActivity(Guid.NewGuid(), Exercises.Snapshot("Bench press", MeasurementForm.WeightAndReps), [reps]);

        Assert.Equal(RoutineChange.FormMismatch, change);
        Assert.Empty(routine.Activities);
    }

    [Fact]
    public void AnActivityWithTargetsWithAnExistingIdIsRejected()
    {
        (Routine routine, Guid[] ids) = RoutineWithActivities(1);

        RoutineChange change = routine.AddActivity(ids[0], Exercises.Snapshot("Bench press", MeasurementForm.WeightAndReps), []);

        Assert.Equal(RoutineChange.DuplicateIdentifier, change);
        _ = Assert.Single(routine.Activities);
    }

    [Fact]
    public void AnActivityWithAnExistingIdIsRejected()
    {
        Routine routine = Routine.Create(Guid.NewGuid(), "Push day");
        Guid activityId = Guid.NewGuid();
        Assert.Equal(RoutineChange.Applied, routine.AddActivity(activityId, Exercises.Custom("Bench press", MeasurementForm.WeightAndReps)));

        RoutineChange change = routine.AddActivity(activityId, Exercises.Custom("Dip", MeasurementForm.Bodyweight));

        Assert.Equal(RoutineChange.DuplicateIdentifier, change);
        Assert.Equal("Bench press", Assert.Single(routine.Activities).Exercise.Name);
    }

    [Fact]
    public void ARemovedActivityIsGone()
    {
        (Routine routine, Guid[] ids) = RoutineWithActivities(3);

        Assert.Equal(RoutineChange.Applied, routine.RemoveActivity(ids[1]));

        Assert.Equal([ids[0], ids[2]], routine.Activities.Select(static activity => activity.Id));
    }

    [Theory]
    [InlineData(2, 0, new[] { 2, 0, 1 })]
    [InlineData(0, 2, new[] { 1, 2, 0 })]
    public void AnActivityMovesToTheGivenPosition(int from, int to, int[] expected)
    {
        (Routine routine, Guid[] ids) = RoutineWithActivities(3);

        Assert.Equal(RoutineChange.Applied, routine.MoveActivity(ids[from], to));

        Assert.Equal(expected.Select(index => ids[index]), routine.Activities.Select(static activity => activity.Id));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void AMoveOutsideTheActivitiesIsRejected(int position)
    {
        (Routine routine, Guid[] ids) = RoutineWithActivities(2);

        Assert.Equal(RoutineChange.InvalidPosition, routine.MoveActivity(ids[0], position));
        Assert.Equal(ids, routine.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public void AnUnknownActivityIsRejected()
    {
        (Routine routine, Guid[] ids) = RoutineWithActivities(2);

        Assert.Equal(RoutineChange.UnknownActivity, routine.RemoveActivity(Guid.NewGuid()));
        Assert.Equal(RoutineChange.UnknownActivity, routine.MoveActivity(Guid.NewGuid(), 0));
        Assert.Equal(RoutineChange.UnknownActivity, routine.SetTargets(Guid.NewGuid(), [Measurements.Lift(60m, 8)]));
        Assert.Equal(ids, routine.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public void TargetsReplaceTheTargetsOfTheActivityInTheGivenOrder()
    {
        (Routine routine, Guid[] ids) = RoutineWithActivities(1);
        Assert.Equal(RoutineChange.Applied, routine.SetTargets(ids[0], [Measurements.Lift(60m, 8)]));

        RoutineChange change = routine.SetTargets(ids[0], [Measurements.Lift(80m, 5), Measurements.Lift(85m, 3)]);

        Assert.Equal(RoutineChange.Applied, change);
        Assert.Equal([Measurements.Lift(80m, 5), Measurements.Lift(85m, 3)], routine.Activities[0].Targets);
    }

    [Fact]
    public void ATargetInAnotherFormIsRejected()
    {
        (Routine routine, Guid[] ids) = RoutineWithActivities(1);
        Assert.Equal(RoutineChange.Applied, routine.SetTargets(ids[0], [Measurements.Lift(60m, 8)]));

        RoutineChange change = routine.SetTargets(
            ids[0],
            [Measurements.Lift(80m, 5), Measurements.Of(MeasurementForm.Reps, kilograms: null, repetitions: 10, seconds: null)]);

        Assert.Equal(RoutineChange.FormMismatch, change);
        Assert.Equal([Measurements.Lift(60m, 8)], routine.Activities[0].Targets);
    }

    [Fact]
    public void ARestoredRoutineKeepsItsActivitiesAndTargets()
    {
        RoutineActivity activity = new(Guid.NewGuid(), Exercises.Snapshot("Squat", MeasurementForm.WeightAndReps), [Measurements.Lift(100m, 5)]);

        Routine routine = Routine.Restore(Guid.NewGuid(), "Legs", [activity]);

        Assert.Equal("Legs", routine.Name);
        Assert.Equal([Measurements.Lift(100m, 5)], Assert.Single(routine.Activities).Targets);
    }

    [Fact]
    public void RestoreRejectsARepeatedActivityId()
    {
        Guid id = Guid.NewGuid();
        RoutineActivity first = new(id, Exercises.Snapshot("Squat", MeasurementForm.WeightAndReps), []);
        RoutineActivity second = new(id, Exercises.Snapshot("Lunge", MeasurementForm.WeightAndReps), []);

        _ = Assert.Throws<InvalidDataException>(() => Routine.Restore(Guid.NewGuid(), "Legs", [first, second]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RestoreRejectsARoutineWithoutAName(string name)
    {
        _ = Assert.Throws<InvalidDataException>(() => Routine.Restore(Guid.NewGuid(), name, []));
    }

    [Fact]
    public void AnActivityRejectsATargetInAnotherForm()
    {
        _ = Assert.Throws<ArgumentException>(() => new RoutineActivity(
            Guid.NewGuid(),
            Exercises.Snapshot("Squat", MeasurementForm.WeightAndReps),
            [Measurements.Of(MeasurementForm.Reps, kilograms: null, repetitions: 10, seconds: null)]));
    }

    private static (Routine Routine, Guid[] ActivityIds) RoutineWithActivities(int count)
    {
        Routine routine = Routine.Create(Guid.NewGuid(), "Full body");
        Guid[] ids = [.. Enumerable.Range(0, count).Select(static _ => Guid.NewGuid())];
        foreach (Guid id in ids)
        {
            Assert.Equal(RoutineChange.Applied, routine.AddActivity(id, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));
        }

        return (routine, ids);
    }
}
