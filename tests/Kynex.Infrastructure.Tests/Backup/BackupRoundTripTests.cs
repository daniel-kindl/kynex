using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.Backup;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

public sealed class BackupRoundTripTests
{
    [Fact]
    public async Task TheFileHasTheCountsAndTheVersionOfTheHistory()
    {
        using BackupReader reader = BackupReader.Open(new MemoryStream(await BackupFiles.ExportFixtureAsync()), BackupLimits.Default);
        HistoryDigest digest = reader.Validate();

        Assert.Equal(new BackupCounts(2, 8, 1, 1, 2, 1), reader.Summary.Counts);
        Assert.Equal(BackupFormat.CurrentSchemaVersion, reader.Summary.SchemaVersion);
        Assert.Equal(BackupFiles.Now, reader.Summary.CreatedAt);
        Assert.Equal([BackupHistory.StrengthId, BackupHistory.CardioId], digest.Workouts.Select(static workout => workout.Id));
    }

    [Fact]
    public async Task TheLibraryKeepsEachRecord()
    {
        using BackupReader reader = BackupReader.Open(new MemoryStream(await BackupFiles.ExportFixtureAsync()), BackupLimits.Default);
        BackupLibrary library = reader.Library;

        Assert.Equal([BackupHistory.Landmine, BackupHistory.OldCurl], library.CustomExercises.OrderBy(static exercise => exercise.Id));
        Routine pushDay = Assert.Single(library.Routines);
        Assert.Equal("Push day", pushDay.Name);
        Assert.Equal(CardioType.IndoorCycling, pushDay.Activities[1].CardioType);
        Assert.Equal(TimeSpan.FromSeconds(180), pushDay.Activities[0].Rest);
        Assert.Equal(2, pushDay.Activities[0].Targets.Count);
        Assert.True(library.Schedule.RemindersEnabled);
        Assert.Equal(new ScheduleAssignment(BackupHistory.AssignmentId, BackupHistory.PushDayId, DayOfWeek.Monday, new TimeOnly(7, 30)), Assert.Single(library.Schedule.Assignments));
        Assert.True(library.Schedule.IsSkipped(BackupHistory.AssignmentId, new DateOnly(2026, 3, 9)));
        Assert.Equal([BackupHistory.Arm, BackupHistory.Chest], library.Sensors);
        Assert.Equal(new WorkoutTombstone(BackupHistory.DeletedId, 2, BackupHistory.Start.AddDays(3)), Assert.Single(library.Tombstones));
    }

    [Fact]
    public async Task TheSettingsKeepEachValue()
    {
        using BackupReader reader = BackupReader.Open(new MemoryStream(await BackupFiles.ExportFixtureAsync()), BackupLimits.Default);
        BackupSettings settings = reader.Library.Settings;

        Assert.Equal(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles), settings.Units);
        Assert.Equal(TimeSpan.FromSeconds(100), settings.GlobalRest);
        Assert.Equal(35, settings.Zones!.Age);
        Assert.Null(settings.Zones.MaximumBpm);
        Assert.Equal(TimeSpan.FromSeconds(150), settings.ExerciseRests[BackupHistory.LandmineId]);
        Assert.Equal(new HashSet<Guid> { BackupHistory.Bench.Id, BackupHistory.LandmineId }, settings.Favorites);
    }

    [Fact]
    public async Task TheSameHistoryGivesTheSameContentChecksums()
    {
        HistoryDigest first = BackupFiles.Digest(await BackupFiles.ExportFixtureAsync());
        HistoryDigest second = BackupFiles.Digest(await BackupFiles.ExportFixtureAsync());

        Assert.Equal(first.Workouts, second.Workouts);
        Assert.Equal(first.Routines, second.Routines);
        Assert.Equal(first.Exercises, second.Exercises);
        Assert.Equal(first.Settings, second.Settings);
        Assert.Equal(first.Schedule, second.Schedule);
    }

    [Fact]
    public async Task AnEmptyStoreGivesAValidBackup()
    {
        using TemporaryDatabase database = new();

        HistoryDigest digest = BackupFiles.Digest(await BackupFiles.ExportAsync(BackupFiles.Open(database)));

        Assert.Empty(digest.Workouts);
        Assert.Empty(digest.Tombstones);
    }

    [Fact]
    public async Task TheBackupLeavesOutAnOpenWorkout()
    {
        using TemporaryDatabase database = new();
        SqliteWorkoutStore store = BackupFiles.Open(database);
        await BackupHistory.FillAsync(store);
        WorkoutSessionCommands sessions = new(store, new ManualTimeProvider(BackupFiles.Now));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.StartAsync(TestContext.Current.CancellationToken)).Outcome);

        HistoryDigest digest = BackupFiles.Digest(await BackupFiles.ExportAsync(store));

        Assert.Equal(2, digest.Workouts.Count);
    }
}
