using System;
using System.Collections.Generic;
using Kynex.Core.Backup;
using Xunit;

namespace Kynex.Core.Tests.Backup;

public sealed class RestoreLibraryPlanTests
{
    private static readonly Guid s_routine = new(0x5e5e0002, 0, 0x4000, 0x80, 0, 0, 0, 0, 0, 0, 2);
    private static readonly RecordKey s_routineKey = new(RestoreKind.Routine, s_routine);
    private static readonly RecordKey s_settingsKey = new(RestoreKind.Settings, Guid.Empty);

    [Fact]
    public void ARoutineThatThePhoneDeletedIsAddedByName()
    {
        RestorePreview preview = RestorePlanner.Preview(Routines(Routine("a")), Digests.Empty, RestoreMode.Merge);

        RestoreItem item = Assert.Single(preview.Items);
        Assert.Equal(RestoreAction.Add, item.Action);
        Assert.Equal("Push day", item.Name);
        Assert.Equal(new RestoreStep(s_routineKey, RestoreStepKind.Insert, 0), Assert.Single(Resolve(preview, []).Steps));
    }

    [Theory]
    [InlineData(ConflictChoice.KeepLocal, null)]
    [InlineData(ConflictChoice.UseBackup, RestoreStepKind.Overwrite)]
    [InlineData(ConflictChoice.KeepBoth, RestoreStepKind.InsertCopy)]
    public void AChangedRoutineIsAConflict(ConflictChoice choice, RestoreStepKind? step)
    {
        RestorePreview preview = RestorePlanner.Preview(Routines(Routine("a")), Routines(Routine("b")), RestoreMode.Merge);

        RestorePlan plan = Resolve(preview, new Dictionary<RecordKey, ConflictChoice> { [s_routineKey] = choice });

        Assert.Equal([ConflictChoice.KeepLocal, ConflictChoice.UseBackup, ConflictChoice.KeepBoth], RestorePreview.Choices(RestoreKind.Routine));
        Assert.Equal(step is { } kind ? [new RestoreStep(s_routineKey, kind, 0)] : [], plan.Steps);
    }

    [Fact]
    public void AReplaceRemovesALocalRoutineThatTheFileDoesNotHave()
    {
        RestorePreview preview = RestorePlanner.Preview(Digests.Empty, Routines(Routine("a")), RestoreMode.Replace);

        Assert.Equal(RestoreAction.RemoveLocal, Assert.Single(preview.Items).Action);
        Assert.Equal(new RestoreStep(s_routineKey, RestoreStepKind.Delete, 0), Assert.Single(Resolve(preview, []).Steps));
    }

    [Fact]
    public void AnExerciseFollowsTheSameRules()
    {
        HistoryDigest backup = Digests.Empty with { Exercises = [new RecordDigest(s_routine, "Landmine", "a")] };

        RestorePreview preview = RestorePlanner.Preview(backup, Digests.Empty, RestoreMode.Merge);

        Assert.Equal(new RecordKey(RestoreKind.Exercise, s_routine), Assert.Single(preview.Items).Key);
    }

    [Fact]
    public void SettingsOnAPhoneWithoutSettingsAreAdded()
    {
        RestorePreview preview = RestorePlanner.Preview(Digests.Empty with { Settings = "a" }, Digests.Empty, RestoreMode.Merge);

        Assert.Equal(new RestoreItem(s_settingsKey, RestoreAction.Add, Name: null, StartedAt: null), Assert.Single(preview.Items));
        Assert.Equal(new RestoreStep(s_settingsKey, RestoreStepKind.Insert, 0), Assert.Single(Resolve(preview, []).Steps));
    }

    [Fact]
    public void OtherSettingsAreAConflictWithoutKeepBoth()
    {
        RestorePreview preview = RestorePlanner.Preview(Digests.Empty with { Settings = "a" }, Digests.Empty with { Settings = "b" }, RestoreMode.Merge);

        Assert.Equal(RestoreAction.Conflict, Assert.Single(preview.Items).Action);
        Assert.Equal([ConflictChoice.KeepLocal, ConflictChoice.UseBackup], RestorePreview.Choices(RestoreKind.Settings));
        _ = Assert.Throws<ArgumentException>(() => Resolve(preview, new Dictionary<RecordKey, ConflictChoice> { [s_settingsKey] = ConflictChoice.KeepBoth }));
    }

    [Fact]
    public void AReplaceWithoutAScheduleClearsTheLocalSchedule()
    {
        RecordKey schedule = new(RestoreKind.Schedule, Guid.Empty);

        RestorePreview preview = RestorePlanner.Preview(Digests.Empty, Digests.Empty with { Schedule = "a" }, RestoreMode.Replace);

        Assert.Equal(RestoreAction.RemoveLocal, Assert.Single(preview.Items).Action);
        Assert.Equal(new RestoreStep(schedule, RestoreStepKind.Delete, 0), Assert.Single(Resolve(preview, []).Steps));
    }

    [Fact]
    public void TheSameSettingsAreIdentical()
    {
        HistoryDigest side = Digests.Empty with { Settings = "a", Schedule = "b" };

        RestorePreview preview = RestorePlanner.Preview(side, side, RestoreMode.Merge);

        Assert.All(preview.Items, static item => Assert.Equal(RestoreAction.Identical, item.Action));
        Assert.Equal(2, preview.Count(RestoreAction.Identical));
    }

    private static RecordDigest Routine(string content)
    {
        return new RecordDigest(s_routine, "Push day", content);
    }

    private static HistoryDigest Routines(RecordDigest routine)
    {
        return Digests.Empty with { Routines = [routine] };
    }

    private static RestorePlan Resolve(RestorePreview preview, Dictionary<RecordKey, ConflictChoice> choices)
    {
        return RestorePlanner.Resolve(preview, choices);
    }
}
