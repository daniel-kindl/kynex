using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Core.Training;
using Kynex.Infrastructure.Backup;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

public sealed class RestoreAtomicityTests : IDisposable
{
    private static readonly Guid s_local = BackupHistory.Fixed(0x55555555, 1);
    private readonly RestoreHarness _phone = new();

    [Theory]
    [InlineData((int)RestoreStage.Snapshot, RestoreRecovery.None)]
    [InlineData((int)RestoreStage.Staging, RestoreRecovery.None)]
    [InlineData((int)RestoreStage.Pending, RestoreRecovery.NotApplied)]
    public async Task AnInterruptionBeforeTheCopyKeepsThePreviousState(int stage, RestoreRecovery recovery)
    {
        _ = await FillLocalAsync();
        string before = _phone.Dump();

        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), RestoreMode.Replace, fault: StopAt((RestoreStage)stage));
        RestoreRecovery found = await _phone.Backup().RecoverAsync(TestContext.Current.CancellationToken);

        Assert.Equal(recovery, found);
        Assert.Equal(before, _phone.Dump());
        Assert.Empty(Directory.EnumerateFiles(_phone.WorkFolder));
    }

    [Theory]
    [InlineData((int)RestoreStage.Copy)]
    [InlineData((int)RestoreStage.Live)]
    public async Task AnInterruptionAfterTheCopyKeepsTheRestoredState(int stage)
    {
        _ = await FillLocalAsync();
        byte[] file = await BackupFiles.ExportFixtureAsync();

        await _phone.RestoreAsync(file, RestoreMode.Replace, fault: StopAt((RestoreStage)stage));
        RestoreRecovery found = await _phone.Backup().RecoverAsync(TestContext.Current.CancellationToken);

        Assert.Equal(RestoreRecovery.Completed, found);
        Assert.Equal(BackupFiles.Digest(file).Workouts, (await _phone.DigestAsync()).Workouts);
        Assert.Empty(Directory.EnumerateFiles(_phone.WorkFolder));
    }

    [Theory]
    [InlineData((int)RestoreStage.Snapshot)]
    [InlineData((int)RestoreStage.Staging)]
    [InlineData((int)RestoreStage.Pending)]
    [InlineData((int)RestoreStage.Copy)]
    [InlineData((int)RestoreStage.Live)]
    public async Task AFailureAtEachStageKeepsThePreviousState(int stage)
    {
        _ = await FillLocalAsync();
        string before = _phone.Dump();
        byte[] file = await BackupFiles.ExportFixtureAsync();

        BackupException failure = await Assert.ThrowsAsync<BackupException>(() => _phone.RestoreAsync(file, RestoreMode.Replace, fault: FailAt((RestoreStage)stage)));

        Assert.Equal(BackupFailure.StoreFailed, failure.Failure);
        Assert.Equal(before, _phone.Dump());
        Assert.Equal(RestoreRecovery.None, await _phone.Backup().RecoverAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ALiveStoreThatFailsItsCheckAfterTheCopyGetsTheSnapshotBackAtLaunch()
    {
        _ = await FillLocalAsync();
        string before = _phone.Dump();
        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), RestoreMode.Replace, fault: StopAt(RestoreStage.Copy));
        BreakForeignKey(_phone.Database.Path);

        RestoreRecovery found = await _phone.Backup().RecoverAsync(TestContext.Current.CancellationToken);

        Assert.Equal(RestoreRecovery.RolledBack, found);
        Assert.Equal(before, _phone.Dump());
        Assert.Empty(Directory.EnumerateFiles(_phone.WorkFolder));
    }

    [Fact]
    public async Task AnOpenWorkoutStopsTheRestore()
    {
        WorkoutSessionCommands sessions = new(_phone.Store(), new ManualTimeProvider(BackupFiles.Now));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.StartAsync(TestContext.Current.CancellationToken)).Outcome);
        string before = _phone.Dump();
        byte[] file = await BackupFiles.ExportFixtureAsync();

        BackupException failure = await Assert.ThrowsAsync<BackupException>(() => _phone.RestoreAsync(file, RestoreMode.Merge));

        Assert.Equal(BackupFailure.WorkoutOpen, failure.Failure);
        Assert.Equal(before, _phone.Dump());
    }

    [Fact]
    public async Task AChangeAfterThePreviewStopsTheRestore()
    {
        SqliteBackupStore backup = _phone.Backup();
        (StagedBackup staged, RestorePreview preview) = await RestoreHarness.PreviewAsync(backup, await BackupFiles.ExportFixtureAsync(), RestoreMode.Merge);
        _ = await FillLocalAsync();

        BackupException failure = await Assert.ThrowsAsync<BackupException>(() =>
            backup.RestoreAsync(staged, RestorePlanner.Resolve(preview, new Dictionary<RecordKey, ConflictChoice>()), RestoreHarness.RestoredAt, TestContext.Current.CancellationToken));

        Assert.Equal(BackupFailure.Changed, failure.Failure);
        Assert.Equal(0, _phone.Database.Scalar("SELECT count(*) FROM restore_marker"));
    }

    public void Dispose()
    {
        _phone.Dispose();
    }

    private static Func<RestoreStage, RestoreFault> StopAt(RestoreStage stage)
    {
        return current => current == stage ? RestoreFault.Stop : RestoreFault.None;
    }

    private static Func<RestoreStage, RestoreFault> FailAt(RestoreStage stage)
    {
        return current => current == stage ? RestoreFault.Fail : RestoreFault.None;
    }

    /// <summary>Adds a routine activity of no routine, so the foreign key check of the live store fails.</summary>
    /// <param name="path">The path of the live store.</param>
    private static void BreakForeignKey(string path)
    {
        using SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = false, Pooling = false }.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO routine_activity (id, routine_id, ordinal, exercise_name, measurement_form) VALUES ('orphan', 'no-routine', 0, 'Squat', 'reps');";
        _ = command.ExecuteNonQuery();
    }

    private Task<bool> FillLocalAsync()
    {
        return _phone.Store().UpdateAsync("fill local", static unit =>
        {
            unit.Save(FixtureWorkouts.Strength(s_local, revision: 1));
            unit.SaveDisplayUnits(new DisplayUnits(WeightUnit.Kilograms, DistanceUnit.Kilometres));
            return true;
        }, TestContext.Current.CancellationToken);
    }
}
