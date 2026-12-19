using System;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

public sealed class RestoreReplaceTests : IDisposable
{
    private static readonly Guid s_localOnly = BackupHistory.Fixed(0x66666666, 1);
    private static readonly Guid s_localRoutine = BackupHistory.Fixed(0x66666666, 2);
    private readonly RestoreHarness _phone = new();

    [Fact]
    public async Task AReplaceMakesTheHistoryTheSameAsTheFile()
    {
        _ = await FillLocalAsync();
        byte[] file = await BackupFiles.ExportFixtureAsync();

        await _phone.RestoreAsync(file, RestoreMode.Replace);

        HistoryDigest restored = await _phone.DigestAsync();
        HistoryDigest backup = BackupFiles.Digest(file);
        Assert.Equal(backup.Workouts, restored.Workouts);
        Assert.Equal(backup.Routines, restored.Routines);
        Assert.Equal(backup.Exercises, restored.Exercises);
        Assert.Equal(backup.Settings, restored.Settings);
    }

    [Fact]
    public async Task AReplaceDeletesALocalWorkoutWithATombstoneAndRemovesALocalRoutine()
    {
        _ = await FillLocalAsync();

        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), RestoreMode.Replace);

        Assert.Equal(2, _phone.Database.Scalar($"SELECT revision FROM workout_tombstone WHERE session_id = '{s_localOnly}'"));
        Assert.Equal(0, _phone.Database.Scalar($"SELECT count(*) FROM routine WHERE id = '{s_localRoutine}'"));
    }

    [Fact]
    public async Task AReplaceWithAnEmptyFileResetsTheSettings()
    {
        using TemporaryDatabase empty = new();
        byte[] file = await BackupFiles.ExportAsync(BackupFiles.Open(empty));
        _ = await _phone.Store().UpdateAsync("settings", static unit =>
        {
            unit.SaveDisplayUnits(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles));
            unit.SetFavorite(BackupHistory.Bench.Id, isFavorite: true);
            unit.SaveTimerAlert(TimerAlertMode.Off);
            return true;
        }, TestContext.Current.CancellationToken);

        await _phone.RestoreAsync(file, RestoreMode.Replace);

        Assert.Equal(0, _phone.Database.Scalar("SELECT count(*) FROM display_setting"));
        Assert.Equal(0, _phone.Database.Scalar("SELECT count(*) FROM favorite_exercise"));
        Assert.Equal(0, _phone.Database.Scalar("SELECT count(*) FROM training_setting WHERE timer_alert IS NOT NULL"));
    }

    public void Dispose()
    {
        _phone.Dispose();
    }

    private Task<bool> FillLocalAsync()
    {
        return _phone.Store().UpdateAsync("fill local", static unit =>
        {
            unit.Save(FixtureWorkouts.Strength(s_localOnly, revision: 1));
            unit.SaveRoutine(Routine.Restore(s_localRoutine, "Legs", []));
            return true;
        }, TestContext.Current.CancellationToken);
    }
}
