using System;
using System.Collections.Generic;
using Kynex.Core.Backup;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Backup;

public sealed class RestorePlannerTests
{
    private static readonly Guid s_workout = new(0x5e5e0001, 0, 0x4000, 0x80, 0, 0, 0, 0, 0, 0, 1);
    private static readonly DateTimeOffset s_start = new(2026, 3, 2, 6, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ANewWorkoutIsAddedWithTheRevisionOfTheFile()
    {
        RestorePreview preview = RestorePlanner.Preview(Digests.With(Workout(4, "a")), Digests.Empty, RestoreMode.Merge);

        Assert.Equal(RestoreAction.Add, Assert.Single(preview.Items).Action);
        Assert.Equal(new RestoreStep(WorkoutKey, RestoreStepKind.Insert, 4), Assert.Single(Resolve(preview).Steps));
    }

    [Fact]
    public void ANewWorkoutThatTheSyncKnowsGetsAHigherRevision()
    {
        HistoryDigest local = Digests.Empty with { KnownRevisions = new Dictionary<Guid, long> { [s_workout] = 6 } };

        RestorePlan plan = Resolve(RestorePlanner.Preview(Digests.With(Workout(4, "a")), local, RestoreMode.Merge));

        Assert.Equal(7, Assert.Single(plan.Steps).Revision);
    }

    [Fact]
    public void TheSameWorkoutIsIdenticalAlsoWithAnotherRevision()
    {
        RestorePreview preview = RestorePlanner.Preview(Digests.With(Workout(4, "a")), Digests.With(Workout(2, "a")), RestoreMode.Merge);

        Assert.Equal(RestoreAction.Identical, Assert.Single(preview.Items).Action);
        Assert.Empty(Resolve(preview).Steps);
    }

    [Theory]
    [InlineData(ConflictChoice.KeepLocal, null, 0)]
    [InlineData(ConflictChoice.UseBackup, RestoreStepKind.Overwrite, 10)]
    [InlineData(ConflictChoice.KeepBoth, RestoreStepKind.InsertCopy, 4)]
    public void AChangedWorkoutIsAConflictThatTheUserResolves(ConflictChoice choice, RestoreStepKind? step, long revision)
    {
        RestorePreview preview = RestorePlanner.Preview(Digests.With(Workout(4, "a")), Digests.With(Workout(9, "b")), RestoreMode.Merge);
        RestoreItem conflict = Assert.Single(preview.Conflicts);

        RestorePlan plan = RestorePlanner.Resolve(preview, new Dictionary<RecordKey, ConflictChoice> { [conflict.Key] = choice });

        Assert.Equal(s_start, conflict.StartedAt);
        Assert.False(conflict.BackupDeletes);
        Assert.Equal(step is { } kind ? [new RestoreStep(WorkoutKey, kind, revision)] : [], plan.Steps);
    }

    [Theory]
    [InlineData(RestoreMode.Merge)]
    [InlineData(RestoreMode.Replace)]
    public void AWorkoutDeletedOnThePhoneDoesNotComeBack(RestoreMode mode)
    {
        HistoryDigest local = Digests.Empty with { Tombstones = [new WorkoutTombstone(s_workout, 3, s_start)] };

        RestorePreview preview = RestorePlanner.Preview(Digests.With(Workout(4, "a")), local, mode);

        Assert.Equal(RestoreAction.DeletedOnPhone, Assert.Single(preview.Items).Action);
        Assert.Empty(Resolve(preview).Steps);
    }

    [Fact]
    public void ANewerDeletionInTheFileDeletesTheLocalWorkout()
    {
        HistoryDigest backup = Digests.Empty with { Tombstones = [new WorkoutTombstone(s_workout, 5, s_start)] };

        RestorePreview preview = RestorePlanner.Preview(backup, Digests.With(Workout(4, "a")), RestoreMode.Merge);

        Assert.Equal(RestoreAction.DeleteLocal, Assert.Single(preview.Items).Action);
        Assert.Equal(new RestoreStep(WorkoutKey, RestoreStepKind.Delete, 5), Assert.Single(Resolve(preview).Steps));
    }

    [Theory]
    [InlineData(ConflictChoice.KeepLocal, null, 0)]
    [InlineData(ConflictChoice.UseBackup, RestoreStepKind.Delete, 6)]
    [InlineData(ConflictChoice.KeepBoth, RestoreStepKind.MoveThenDelete, 6)]
    public void ADeletionOfAWorkoutThatThePhoneChangedLaterIsAConflict(ConflictChoice choice, RestoreStepKind? step, long revision)
    {
        HistoryDigest backup = Digests.Empty with { Tombstones = [new WorkoutTombstone(s_workout, 3, s_start)] };
        RestorePreview preview = RestorePlanner.Preview(backup, Digests.With(Workout(5, "a")), RestoreMode.Merge);
        RestoreItem conflict = Assert.Single(preview.Conflicts);

        RestorePlan plan = RestorePlanner.Resolve(preview, new Dictionary<RecordKey, ConflictChoice> { [conflict.Key] = choice });

        Assert.True(conflict.BackupDeletes);
        Assert.Equal(step is { } kind ? [new RestoreStep(WorkoutKey, kind, revision)] : [], plan.Steps);
    }

    [Fact]
    public void ATombstoneOfAnUnknownWorkoutIsKept()
    {
        HistoryDigest backup = Digests.Empty with { Tombstones = [new WorkoutTombstone(s_workout, 3, s_start)] };

        RestorePreview preview = RestorePlanner.Preview(backup, Digests.Empty, RestoreMode.Merge);

        Assert.Equal(RestoreAction.AddTombstone, Assert.Single(preview.Items).Action);
        Assert.Equal(new RestoreStep(WorkoutKey, RestoreStepKind.InsertTombstone, 3), Assert.Single(Resolve(preview).Steps));
    }

    [Fact]
    public void ATombstoneOnBothSidesIsIdentical()
    {
        HistoryDigest side = Digests.Empty with { Tombstones = [new WorkoutTombstone(s_workout, 3, s_start)] };

        Assert.Equal(RestoreAction.Identical, Assert.Single(RestorePlanner.Preview(side, side, RestoreMode.Replace).Items).Action);
    }

    [Fact]
    public void AMergeKeepsALocalWorkoutThatTheFileDoesNotHave()
    {
        RestorePreview preview = RestorePlanner.Preview(Digests.Empty, Digests.With(Workout(2, "a")), RestoreMode.Merge);

        Assert.Empty(preview.Items);
    }

    [Fact]
    public void AReplaceDeletesALocalWorkoutThatTheFileDoesNotHave()
    {
        RestorePreview preview = RestorePlanner.Preview(Digests.Empty, Digests.With(Workout(2, "a")), RestoreMode.Replace);

        Assert.Equal(RestoreAction.RemoveLocal, Assert.Single(preview.Items).Action);
        Assert.Equal(new RestoreStep(WorkoutKey, RestoreStepKind.Delete, 3), Assert.Single(Resolve(preview).Steps));
    }

    [Fact]
    public void AReplaceWritesTheFileWithoutAConflict()
    {
        RestorePreview preview = RestorePlanner.Preview(Digests.With(Workout(4, "a")), Digests.With(Workout(9, "b")), RestoreMode.Replace);

        Assert.Equal(RestoreAction.ReplaceLocal, Assert.Single(preview.Items).Action);
        Assert.Empty(preview.Conflicts);
        Assert.Equal(new RestoreStep(WorkoutKey, RestoreStepKind.Overwrite, 10), Assert.Single(Resolve(preview).Steps));
    }

    [Fact]
    public void AReplaceAppliesEachDeletionOfTheFile()
    {
        HistoryDigest backup = Digests.Empty with { Tombstones = [new WorkoutTombstone(s_workout, 3, s_start)] };

        RestorePreview preview = RestorePlanner.Preview(backup, Digests.With(Workout(8, "a")), RestoreMode.Replace);

        Assert.Equal(RestoreAction.DeleteLocal, Assert.Single(preview.Items).Action);
        Assert.Equal(new RestoreStep(WorkoutKey, RestoreStepKind.Delete, 9), Assert.Single(Resolve(preview).Steps));
    }

    [Fact]
    public void AMissingChoiceIsRefused()
    {
        RestorePreview preview = RestorePlanner.Preview(Digests.With(Workout(4, "a")), Digests.With(Workout(9, "b")), RestoreMode.Merge);

        _ = Assert.Throws<ArgumentException>(() => Resolve(preview));
    }

    private static RecordKey WorkoutKey => new(RestoreKind.Workout, s_workout);

    private static WorkoutDigest Workout(long revision, string content)
    {
        return new WorkoutDigest(s_workout, revision, content, s_start);
    }

    private static RestorePlan Resolve(RestorePreview preview)
    {
        return RestorePlanner.Resolve(preview, new Dictionary<RecordKey, ConflictChoice>());
    }
}
