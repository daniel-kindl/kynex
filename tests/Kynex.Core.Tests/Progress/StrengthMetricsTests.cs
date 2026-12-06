using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Progress;
using Kynex.Core.Tests.Training;
using Kynex.Core.Training;
using Xunit;
using static Kynex.Core.Tests.Progress.Workouts;

namespace Kynex.Core.Tests.Progress;

/// <summary>
/// STR-001, AC-008 and AC-025: lifted volume, muscle shares and records from completed working sets. Each expected value
/// is a literal that the test states, not a value that the code under test computes.
/// </summary>
public sealed class StrengthMetricsTests
{
    private static readonly ExerciseSnapshot s_bench = BuiltIn("bench-press");
    private static readonly ExerciseSnapshot s_assistedPullUp = BuiltIn("assisted-pull-up");
    private static readonly ExerciseSnapshot s_pullUp = BuiltIn("pull-up");

    [Fact]
    public void TheBenchPressListsTwoPrimaryGroupsAndOneSecondaryGroup()
    {
        MuscleTargets targets = MuscleGroups.For(s_bench);

        Assert.Equal([MuscleGroup.Chest, MuscleGroup.Triceps], targets.Primary);
        Assert.Equal([MuscleGroup.Shoulders], targets.Secondary);
    }

    [Fact]
    public void EachBuiltInExerciseListsAPrimaryGroupThatIsNotAlsoSecondary()
    {
        Assert.All(BuiltInExercises.All, static exercise =>
        {
            MuscleTargets targets = MuscleGroups.For(ExerciseSnapshot.Of(exercise));
            Assert.NotEmpty(targets.Primary);
            Assert.Empty(targets.Primary.Intersect(targets.Secondary));
        });
    }

    [Fact]
    public void ACustomExerciseListsNoMuscleGroup()
    {
        MuscleTargets targets = MuscleGroups.For(Exercises.Snapshot("Sled push", MeasurementForm.WeightAndReps));

        Assert.Empty(targets.Primary);
        Assert.Empty(targets.Secondary);
    }

    [Fact]
    public void Str001FixtureThreeSplitsTheVolumeAmongThePrimaryGroupsBeforeAndAfterACorrection()
    {
        WorkingSet set = Set(Measurements.Lift(50m, 10), T0.AddMinutes(5));
        WorkoutSession workout = Completed(T0, (s_bench, [set]));

        StrengthVolume before = StrengthMetrics.Volume([workout]);
        Assert.Equal(500m, before.Total);
        Assert.Equal(250m, before.ShareOf(MuscleGroup.Chest));
        Assert.Equal(250m, before.ShareOf(MuscleGroup.Triceps));
        Assert.Equal(0m, before.ShareOf(MuscleGroup.Shoulders));
        Assert.Equal(0m, before.Unassigned);

        Assert.Equal(SessionChange.Applied, workout.Correct(edit => edit.CorrectSet(set.Id, Measurements.Lift(40m, 10))));

        StrengthVolume after = StrengthMetrics.Volume([workout]);
        Assert.Equal(400m, after.Total);
        Assert.Equal(200m, after.ShareOf(MuscleGroup.Chest));
        Assert.Equal(200m, after.ShareOf(MuscleGroup.Triceps));
        Assert.Equal(0m, after.ShareOf(MuscleGroup.Shoulders));
    }

    [Fact]
    public void Str001FixtureFourGivesTheRecordToLessAssistanceBeforeAndAfterACorrection()
    {
        WorkingSet twenty = Set(Assisted(20m, 8), T0.AddMinutes(5));
        WorkingSet twentyFive = Set(Assisted(25m, 8), T0.AddMinutes(8));
        WorkoutSession workout = Completed(T0, (s_assistedPullUp, [twenty, twentyFive]));
        ExerciseKey key = ExerciseKey.Of(s_assistedPullUp);

        StrengthRecord before = Assert.Single(StrengthMetrics.Records([workout], key));
        Assert.Equal(RecordKind.LeastAssistance, before.Kind);
        Assert.Equal(8, before.Repetitions);
        Assert.Equal(twenty.Id, before.SetId);
        Assert.Equal(0m, StrengthMetrics.Volume([workout]).Total);
        Assert.Equal(0m, StrengthMetrics.LiftedVolume(twenty));
        Assert.Equal(0m, StrengthMetrics.LiftedVolume(twentyFive));

        Assert.Equal(SessionChange.Applied, workout.Correct(edit => edit.CorrectSet(twenty.Id, Assisted(30m, 8))));

        StrengthRecord after = Assert.Single(StrengthMetrics.Records([workout], key));
        Assert.Equal(twentyFive.Id, after.SetId);
        Assert.Equal(25m, after.Measurement.Weight!.Kilograms);
        Assert.Equal(0m, StrengthMetrics.Volume([workout]).Total);
    }

    [Fact]
    public void AssistanceRecordsAreKeptForEachRepCount()
    {
        WorkingSet eightReps = Set(Assisted(20m, 8), T0.AddMinutes(5));
        WorkingSet fiveReps = Set(Assisted(30m, 5), T0.AddMinutes(8));
        WorkoutSession workout = Completed(T0, (s_assistedPullUp, [eightReps, fiveReps]));

        IReadOnlyList<StrengthRecord> records = StrengthMetrics.Records([workout], ExerciseKey.Of(s_assistedPullUp));

        Assert.Equal([5, 8], records.Select(static record => record.Repetitions));
        Assert.Equal([fiveReps.Id, eightReps.Id], records.Select(static record => record.SetId));
    }

    [Fact]
    public void AWarmUpSetAddsNoVolumeNoRecordAndNoTrendPoint()
    {
        WorkingSet warmUp = Set(Measurements.Lift(100m, 5), T0.AddMinutes(2), warmup: true);
        WorkingSet working = Set(Measurements.Lift(60m, 5), T0.AddMinutes(6));
        WorkoutSession workout = Completed(T0, (s_bench, [warmUp, working]));
        WorkoutSession onlyWarmUp = Completed(T0.AddDays(2), (s_bench, [Set(Measurements.Lift(40m, 5), T0.AddDays(2).AddMinutes(2), warmup: true)]));
        ExerciseKey key = ExerciseKey.Of(s_bench);

        Assert.Equal(300m, StrengthMetrics.Volume([workout, onlyWarmUp]).Total);
        StrengthRecord record = Assert.Single(StrengthMetrics.Records([workout, onlyWarmUp], key));
        Assert.Equal(working.Id, record.SetId);
        StrengthPoint point = Assert.Single(StrengthMetrics.Trend([workout, onlyWarmUp], key));
        Assert.Equal(workout.Id, point.SessionId);
        Assert.Equal(300m, point.Value);
    }

    [Fact]
    public void ABodyweightSetGetsNoInventedLoad()
    {
        WorkingSet noLoad = Set(Measurements.Of(MeasurementForm.Bodyweight, kilograms: null, repetitions: 12, seconds: null), T0.AddMinutes(2));
        WorkingSet zeroLoad = Set(Measurements.Of(MeasurementForm.Bodyweight, kilograms: 0m, repetitions: 10, seconds: null), T0.AddMinutes(4));
        WorkingSet addedLoad = Set(Measurements.Of(MeasurementForm.Bodyweight, kilograms: 10m, repetitions: 8, seconds: null), T0.AddMinutes(6));
        WorkoutSession workout = Completed(T0, (s_pullUp, [noLoad, zeroLoad, addedLoad]));

        Assert.Equal(0m, StrengthMetrics.LiftedVolume(noLoad));
        Assert.Equal(0m, StrengthMetrics.LiftedVolume(zeroLoad));
        Assert.Equal(80m, StrengthMetrics.LiftedVolume(addedLoad));
        Assert.Equal(80m, StrengthMetrics.Volume([workout]).Total);
        StrengthRecord record = Assert.Single(StrengthMetrics.Records([workout], ExerciseKey.Of(s_pullUp)));
        Assert.Equal(RecordKind.MostRepetitions, record.Kind);
        Assert.Equal(noLoad.Id, record.SetId);
        Assert.Equal(30m, Assert.Single(StrengthMetrics.Trend([workout], ExerciseKey.Of(s_pullUp))).Value);
    }

    [Fact]
    public void DurationFormsAddNoVolume()
    {
        ExerciseSnapshot plank = BuiltIn("plank");
        ExerciseSnapshot carry = BuiltIn("farmers-carry");
        WorkoutSession workout = Completed(
            T0,
            (plank, [Set(Measurements.Of(MeasurementForm.Duration, kilograms: null, repetitions: null, seconds: 60), T0.AddMinutes(2))]),
            (carry, [Set(Measurements.Of(MeasurementForm.WeightAndDuration, kilograms: 32m, repetitions: null, seconds: 40), T0.AddMinutes(4))]));

        Assert.Equal(0m, StrengthMetrics.Volume([workout]).Total);
        Assert.Equal(RecordKind.LongestDuration, Assert.Single(StrengthMetrics.Records([workout], ExerciseKey.Of(plank))).Kind);
        Assert.Equal(RecordKind.HeaviestLoad, Assert.Single(StrengthMetrics.Records([workout], ExerciseKey.Of(carry))).Kind);
        Assert.Equal(60m, Assert.Single(StrengthMetrics.Trend([workout], ExerciseKey.Of(plank))).Value);
    }

    [Fact]
    public void ATieGoesToTheSetThatWasCompletedFirstInAnyInputOrder()
    {
        WorkingSet first = Set(Measurements.Lift(80m, 5), T0.AddMinutes(5));
        WorkingSet later = Set(Measurements.Lift(80m, 5), T0.AddDays(3).AddMinutes(5));
        WorkoutSession early = Completed(T0, (s_bench, [first]));
        WorkoutSession late = Completed(T0.AddDays(3), (s_bench, [later]));
        ExerciseKey key = ExerciseKey.Of(s_bench);

        Assert.Equal(first.Id, Assert.Single(StrengthMetrics.Records([early, late], key)).SetId);
        Assert.Equal(first.Id, Assert.Single(StrengthMetrics.Records([late, early], key)).SetId);
    }

    [Fact]
    public void ATieAtTheSameTimeGoesToTheLowerSessionIdentifierThenToTheEarlierSet()
    {
        DateTimeOffset at = T0.AddMinutes(5);
        WorkingSet a = Set(Measurements.Lift(80m, 5), at);
        WorkingSet b = Set(Measurements.Lift(80m, 5), at);
        WorkoutSession one = Completed(T0, (s_bench, [a, b]));
        WorkingSet c = Set(Measurements.Lift(80m, 5), at);
        WorkoutSession other = Completed(T0, (s_bench, [c]));
        ExerciseKey key = ExerciseKey.Of(s_bench);
        Guid expected = one.Id.CompareTo(other.Id) < 0 ? a.Id : c.Id;

        Assert.Equal(expected, Assert.Single(StrengthMetrics.Records([one, other], key)).SetId);
        Assert.Equal(expected, Assert.Single(StrengthMetrics.Records([other, one], key)).SetId);
        Assert.Equal(a.Id, Assert.Single(StrengthMetrics.Records([one], key)).SetId);
    }

    [Fact]
    public void ARemovedRecordSetGivesTheRecordToTheNextBestSet()
    {
        WorkingSet best = Set(Measurements.Lift(100m, 5), T0.AddMinutes(5));
        WorkingSet next = Set(Measurements.Lift(95m, 5), T0.AddMinutes(9));
        WorkoutSession workout = Completed(T0, (s_bench, [best, next]));
        ExerciseKey key = ExerciseKey.Of(s_bench);
        Assert.Equal(best.Id, Assert.Single(StrengthMetrics.Records([workout], key)).SetId);

        Assert.Equal(SessionChange.Applied, workout.Correct(edit => edit.RemoveSet(best.Id)));

        Assert.Equal(next.Id, Assert.Single(StrengthMetrics.Records([workout], key)).SetId);
        Assert.Equal(475m, StrengthMetrics.Volume([workout]).Total);
    }

    [Fact]
    public void ADeletedWorkoutGivesTheRecordToTheNextBestSetOfTheWorkoutsThatStay()
    {
        WorkingSet best = Set(Measurements.Lift(100m, 5), T0.AddMinutes(5));
        WorkingSet next = Set(Measurements.Lift(95m, 5), T0.AddDays(1).AddMinutes(5));
        WorkoutSession deleted = Completed(T0, (s_bench, [best]));
        WorkoutSession kept = Completed(T0.AddDays(1), (s_bench, [next]));
        ExerciseKey key = ExerciseKey.Of(s_bench);
        Assert.Equal(best.Id, Assert.Single(StrengthMetrics.Records([deleted, kept], key)).SetId);

        // A deleted workout has a tombstone and no rows, so the store no longer gives it.
        Assert.Equal(next.Id, Assert.Single(StrengthMetrics.Records([kept], key)).SetId);
    }

    [Fact]
    public void LoadRecordsAreKeptForEachRepCount()
    {
        WorkingSet five = Set(Measurements.Lift(100m, 5), T0.AddMinutes(5));
        WorkingSet heavierFive = Set(Measurements.Lift(102.5m, 5), T0.AddMinutes(9));
        WorkingSet three = Set(Measurements.Lift(110m, 3), T0.AddMinutes(12));
        WorkoutSession workout = Completed(T0, (s_bench, [five, heavierFive, three]));

        IReadOnlyList<StrengthRecord> records = StrengthMetrics.Records([workout], ExerciseKey.Of(s_bench));

        Assert.All(records, static record => Assert.Equal(RecordKind.HeaviestLoadForRepetitions, record.Kind));
        Assert.Equal([3, 5], records.Select(static record => record.Repetitions));
        Assert.Equal([three.Id, heavierFive.Id], records.Select(static record => record.SetId));
    }

    [Fact]
    public void OpenAndDiscardedWorkoutsCountNothing()
    {
        WorkoutSession open = Open(T0, (s_bench, [Set(Measurements.Lift(100m, 5), T0.AddMinutes(5))]));
        WorkoutSession discarded = Open(T0.AddDays(1), (s_bench, [Set(Measurements.Lift(100m, 5), T0.AddDays(1).AddMinutes(5))]));
        Assert.Equal(SessionChange.Applied, discarded.Discard(T0.AddDays(1).AddHours(1)));

        Assert.Equal(0m, StrengthMetrics.Volume([open, discarded]).Total);
        Assert.Empty(StrengthMetrics.Records([open, discarded], ExerciseKey.Of(s_bench)));
        Assert.Empty(StrengthMetrics.Trend([open, discarded], ExerciseKey.Of(s_bench)));
        Assert.Empty(StrengthMetrics.Exercises([open, discarded]));
    }

    [Fact]
    public void ACustomExerciseCountsInTheTotalAndInTheUnassignedShare()
    {
        ExerciseSnapshot sled = Exercises.Snapshot("Sled push", MeasurementForm.WeightAndReps);
        WorkoutSession workout = Completed(T0, (sled, [Set(Measurements.Lift(70m, 10), T0.AddMinutes(5))]), (s_bench, [Set(Measurements.Lift(50m, 10), T0.AddMinutes(9))]));

        StrengthVolume volume = StrengthMetrics.Volume([workout]);

        Assert.Equal(1200m, volume.Total);
        Assert.Equal(700m, volume.Unassigned);
        Assert.Equal(250m, volume.ShareOf(MuscleGroup.Chest));
    }

    [Fact]
    public void TheTrendHasOnePointForEachWorkoutTheOldestFirst()
    {
        WorkoutSession later = Completed(T0.AddDays(7), (s_bench, [Set(Measurements.Lift(60m, 5), T0.AddDays(7).AddMinutes(5)), Set(Measurements.Lift(60m, 5), T0.AddDays(7).AddMinutes(8))]));
        WorkoutSession earlier = Completed(T0, (s_bench, [Set(Measurements.Lift(50m, 5), T0.AddMinutes(5))]));
        WorkoutSession other = Completed(T0.AddDays(3), (s_pullUp, [Set(Measurements.Of(MeasurementForm.Bodyweight, kilograms: null, repetitions: 10, seconds: null), T0.AddDays(3).AddMinutes(5))]));

        IReadOnlyList<StrengthPoint> points = StrengthMetrics.Trend([later, other, earlier], ExerciseKey.Of(s_bench));

        Assert.Equal([earlier.Id, later.Id], points.Select(static point => point.SessionId));
        Assert.Equal([250m, 600m], points.Select(static point => point.Value));
        Assert.All(points, static point => Assert.Equal(StrengthMeasure.Volume, point.Measure));
        Assert.Equal(T0, points[0].StartedAt);
    }

    [Fact]
    public void AnAssistedTrendHasTheLeastAssistanceOfEachWorkout()
    {
        WorkoutSession workout = Completed(T0, (s_assistedPullUp, [Set(Assisted(25m, 8), T0.AddMinutes(5)), Set(Assisted(20m, 6), T0.AddMinutes(8))]));

        StrengthPoint point = Assert.Single(StrengthMetrics.Trend([workout], ExerciseKey.Of(s_assistedPullUp)));

        Assert.Equal(StrengthMeasure.LeastAssistance, point.Measure);
        Assert.Equal(20m, point.Value);
    }

    [Fact]
    public void TheExercisesAreTheExercisesWithWorkingSetsOnce()
    {
        WorkoutSession one = Completed(T0, (s_bench, [Set(Measurements.Lift(50m, 5), T0.AddMinutes(5))]), (s_pullUp, []));
        WorkoutSession two = Completed(T0.AddDays(1), (s_bench, [Set(Measurements.Lift(55m, 5), T0.AddDays(1).AddMinutes(5))]));

        ExerciseSnapshot exercise = Assert.Single(StrengthMetrics.Exercises([one, two]));

        Assert.Equal(ExerciseKey.Of(s_bench), ExerciseKey.Of(exercise));
    }

    [Fact]
    public void AnExerciseKeyUsesTheExerciseIdentifierElseTheName()
    {
        Assert.Equal(ExerciseKey.Of(s_bench), ExerciseKey.Of(new ExerciseSnapshot(s_bench.ExerciseId, s_bench.BuiltInKey, "Renamed", s_bench.Form)));
        Assert.Equal(ExerciseKey.Of(new ExerciseSnapshot(exerciseId: null, builtInKey: null, "Old lift", MeasurementForm.Reps)), ExerciseKey.Of(new ExerciseSnapshot(exerciseId: null, builtInKey: null, "Old lift", MeasurementForm.Reps)));
        Assert.NotEqual(ExerciseKey.Of(new ExerciseSnapshot(exerciseId: null, builtInKey: null, "Old lift", MeasurementForm.Reps)), ExerciseKey.Of(new ExerciseSnapshot(exerciseId: null, builtInKey: null, "Other lift", MeasurementForm.Reps)));
    }

    private static SetMeasurement Assisted(decimal kilograms, int repetitions)
    {
        return Measurements.Of(MeasurementForm.AssistedReps, kilograms, repetitions, seconds: null);
    }
}
