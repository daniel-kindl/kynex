using System;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Backup;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

public sealed class BackupValidationTests
{
    [Fact]
    public void AFileThatIsNotAZipFileIsNotABackup()
    {
        BackupFiles.AssertFailure(BackupFailure.NotABackup, [0x50, 0x4b, 0x00, 0x01, 0x02]);
    }

    [Fact]
    public async Task AFileWithAnotherEntryIsNotABackup()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Entries["../escape.json"] = [];

        BackupFiles.AssertFailure(BackupFailure.NotABackup, editor.Build());
    }

    [Fact]
    public async Task AZipFileWithoutAKynexManifestIsNotABackup()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Manifest["format"] = "other-app";

        BackupFiles.AssertFailure(BackupFailure.NotABackup, editor.Build());
    }

    [Fact]
    public async Task AChangedLibraryIsDamaged()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Library["routines"]![0]!["name"] = "Pull day";

        BackupFiles.AssertFailure(BackupFailure.Damaged, editor.Build(fixManifest: false));
    }

    [Fact]
    public async Task AChangedWorkoutIsDamaged()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Workouts[0]["notes"] = "Felt weak";

        BackupFiles.AssertFailure(BackupFailure.Damaged, editor.Build(fixManifest: false));
    }

    [Fact]
    public async Task CountsThatDoNotMatchTheManifestAreDamaged()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Manifest["counts"]!["heartRateEntries"] = 9;

        BackupFiles.AssertFailure(BackupFailure.Damaged, editor.Build());
    }

    [Fact]
    public async Task AManifestSizeBelowTheRealSizeIsDamaged()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Manifest["entries"]![1]!["size"] = 10;

        BackupFiles.AssertFailure(BackupFailure.Damaged, editor.Build(fixManifest: false));
    }

    [Theory]
    [InlineData("formatVersion")]
    [InlineData("schemaVersion")]
    public async Task AFileOfANewerKynexIsRefused(string version)
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Manifest[version] = 1000;

        BackupFiles.AssertFailure(BackupFailure.NewerVersion, editor.Build());
    }

    [Fact]
    public async Task AFileLargerThanTheLimitIsRefused()
    {
        byte[] file = await BackupFiles.ExportFixtureAsync();

        BackupFiles.AssertFailure(BackupFailure.TooLarge, file, BackupLimits.Default with { FileBytes = file.Length - 1 });
    }

    [Fact]
    public async Task AWorkoutLargerThanTheLineLimitIsRefused()
    {
        BackupFiles.AssertFailure(BackupFailure.TooLarge, await BackupFiles.ExportFixtureAsync(), BackupLimits.Default with { LineBytes = 500 });
    }

    [Fact]
    public async Task MoreWorkoutsThanTheLimitAreRefused()
    {
        BackupFiles.AssertFailure(BackupFailure.TooLarge, await BackupFiles.ExportFixtureAsync(), BackupLimits.Default with { Workouts = 1 });
    }

    [Fact]
    public async Task MoreHeartRateEntriesThanTheLimitAreRefused()
    {
        BackupFiles.AssertFailure(BackupFailure.TooLarge, await BackupFiles.ExportFixtureAsync(), BackupLimits.Default with { EntriesPerWorkout = 7 });
    }

    [Fact]
    public async Task AnEntryThatPassesTheCompressionRatioIsRefused()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Library["padding"] = new string(' ', 400_000);

        BackupFiles.AssertFailure(BackupFailure.TooLarge, editor.Build());
    }

    [Fact]
    public async Task AWorkoutTwoTimesIsRefused()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Workouts.Add(editor.Workouts[0].DeepClone().AsObject());
        editor.Manifest["counts"]!["workouts"] = 3;

        BackupFiles.AssertFailure(BackupFailure.InvalidContent, editor.Build());
    }

    [Fact]
    public async Task AWorkoutWithATombstoneInTheSameFileIsRefused()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Library["tombstones"]![0]!["id"] = BackupHistory.StrengthId.ToString("D");

        BackupFiles.AssertFailure(BackupFailure.InvalidContent, editor.Build());
    }

    [Fact]
    public async Task ASetIdentifierInTwoWorkoutsIsRefused()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        JsonObject copy = editor.Workouts[0].DeepClone().AsObject();
        copy["id"] = Guid.NewGuid().ToString("D");
        editor.Workouts.Add(copy);
        editor.Manifest["counts"]!["workouts"] = 3;

        BackupFiles.AssertFailure(BackupFailure.InvalidContent, editor.Build());
    }

    [Fact]
    public async Task AScheduleOfAMissingRoutineIsRefused()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Library["routines"] = new JsonArray();
        editor.Manifest["counts"]!["routines"] = 0;

        BackupFiles.AssertFailure(BackupFailure.InvalidContent, editor.Build());
    }

    [Fact]
    public async Task AFavoriteOfAnUnknownExerciseIsRefused()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Library["settings"]!["favorites"]!.AsArray().Add(Guid.NewGuid().ToString("D"));

        BackupFiles.AssertFailure(BackupFailure.InvalidContent, editor.Build());
    }

    [Fact]
    public async Task ALedgerEntryOfAMissingSensorIsRefused()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Library["sensors"]!.AsArray().RemoveAt(0);

        BackupFiles.AssertFailure(BackupFailure.InvalidContent, editor.Build());
    }

    [Theory]
    [InlineData("distance", -5)]
    [InlineData("average", 900)]
    public async Task AValueOutsideItsRangeIsRefused(string field, int value)
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Workouts[1]["activities"]![0]!["cardio"]![field] = value;

        BackupFiles.AssertFailure(BackupFailure.InvalidContent, editor.Build());
    }

    [Fact]
    public async Task ASetThatDoesNotMatchItsFormIsRefused()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Workouts[0]["activities"]![0]!["sets"]![0]!["seconds"] = 30;

        BackupFiles.AssertFailure(BackupFailure.InvalidContent, editor.Build());
    }

    [Fact]
    public async Task AMissingFieldIsRefused()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        _ = editor.Workouts[0].Remove("notes");

        BackupFiles.AssertFailure(BackupFailure.InvalidContent, editor.Build());
    }

    [Fact]
    public async Task AnOpenWorkoutInTheFileIsRefused()
    {
        ArchiveEditor editor = new(await BackupFiles.ExportFixtureAsync());
        editor.Workouts[0]["periods"]![1]!["end"] = null;

        BackupFiles.AssertFailure(BackupFailure.InvalidContent, editor.Build());
    }
}
