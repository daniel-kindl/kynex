using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

public sealed class RestoreMergeTests : IDisposable
{
    private readonly RestoreHarness _phone = new();

    [Fact]
    public async Task AFreshInstallGetsTheSameHistory()
    {
        byte[] file = await BackupFiles.ExportFixtureAsync();

        await _phone.RestoreAsync(file, RestoreMode.Merge);

        Assert.True(BackupFiles.Digest(file).Matches(await _phone.DigestAsync()));
        Assert.Equal(BackupFiles.Digest(file).Workouts, BackupFiles.Digest(await BackupFiles.ExportAsync(_phone.Store())).Workouts);
        Assert.Equal(8, _phone.Database.Scalar("SELECT count(*) FROM heart_rate_entry"));
        Assert.False(Directory.Exists(_phone.WorkFolder) && Directory.EnumerateFiles(_phone.WorkFolder).Any(static file => !file.EndsWith(".backup", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ASecondRestoreOfTheSameFileChangesNothing()
    {
        byte[] file = await BackupFiles.ExportFixtureAsync();
        await _phone.RestoreAsync(file, RestoreMode.Merge);
        HistoryDigest before = await _phone.DigestAsync();

        (_, RestorePreview preview) = await RestoreHarness.PreviewAsync(_phone.Backup(), file, RestoreMode.Merge);

        Assert.All(preview.Items, static item => Assert.Equal(RestoreAction.Identical, item.Action));
        await _phone.RestoreAsync(file, RestoreMode.Merge);
        Assert.True(before.Matches(await _phone.DigestAsync()));
    }

    [Fact]
    public async Task AMergeKeepsEachLocalWorkoutAndItsLedger()
    {
        _ = await FillLocalAsync(BackupHistory.Fixed(0x77777777, 1), notes: "Local only");
        long entries = _phone.Database.Scalar("SELECT count(*) FROM heart_rate_entry");

        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), RestoreMode.Merge);

        Assert.Equal(1, _phone.Database.Scalar("SELECT count(*) FROM workout_session WHERE notes = 'Local only'"));
        Assert.Equal(entries + 8, _phone.Database.Scalar("SELECT count(*) FROM heart_rate_entry"));
        Assert.Equal(3, _phone.Database.Scalar("SELECT count(*) FROM workout_session WHERE state = 'completed'"));
    }

    [Fact]
    public async Task UseBackupWritesTheFileWithAHigherRevision()
    {
        _ = await FillLocalAsync(BackupHistory.StrengthId, notes: "Changed here", revision: 5);

        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), RestoreMode.Merge, ConflictChoice.UseBackup);

        Assert.Equal(1, _phone.Database.Scalar($"SELECT count(*) FROM workout_session WHERE id = '{BackupHistory.StrengthId}' AND notes = 'Felt strong' AND revision = 6"));
        Assert.Equal(1, _phone.Database.Scalar("SELECT count(*) FROM restore_marker"));
    }

    [Fact]
    public async Task UseBackupReplacesTheLocalLedgerOfAWorkout()
    {
        _ = await _phone.Store().UpdateAsync("fill local", static unit =>
        {
            unit.Save(FixtureWorkouts.Cardio());
            foreach (HeartRateEntry entry in FixtureWorkouts.Ledger().Take(2))
            {
                unit.AppendHeartRate(BackupHistory.CardioId, entry);
            }

            return true;
        }, TestContext.Current.CancellationToken);

        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), RestoreMode.Merge, ConflictChoice.UseBackup);

        Assert.Equal(8, _phone.Database.Scalar($"SELECT count(*) FROM heart_rate_entry WHERE session_id = '{BackupHistory.CardioId}'"));
        Assert.Equal(1, _phone.Database.Scalar($"SELECT count(*) FROM session_zone_view WHERE session_id = '{BackupHistory.CardioId}'"));
        Assert.Equal(2, _phone.Database.Scalar($"SELECT revision FROM workout_session WHERE id = '{BackupHistory.CardioId}'"));
        Assert.Equal(0, _phone.Database.Scalar($"SELECT count(*) FROM workout_tombstone WHERE session_id = '{BackupHistory.CardioId}'"));
    }

    [Fact]
    public async Task KeepLocalKeepsTheLocalWorkout()
    {
        _ = await FillLocalAsync(BackupHistory.StrengthId, notes: "Changed here", revision: 5);

        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), RestoreMode.Merge, ConflictChoice.KeepLocal);

        Assert.Equal(1, _phone.Database.Scalar($"SELECT count(*) FROM workout_session WHERE id = '{BackupHistory.StrengthId}' AND notes = 'Changed here' AND revision = 5"));
    }

    [Fact]
    public async Task KeepBothAddsTheWorkoutOfTheFileWithNewIdentifiers()
    {
        _ = await FillLocalAsync(BackupHistory.StrengthId, notes: "Changed here", revision: 5);

        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), RestoreMode.Merge, ConflictChoice.KeepBoth);

        Assert.Equal(1, _phone.Database.Scalar("SELECT count(*) FROM workout_session WHERE notes = 'Changed here'"));
        Assert.Equal(1, _phone.Database.Scalar($"SELECT count(*) FROM workout_session WHERE notes = 'Felt strong' AND id <> '{BackupHistory.StrengthId}'"));
        Assert.Equal(6, _phone.Database.Scalar("SELECT count(*) FROM session_activity WHERE session_id IN (SELECT id FROM workout_session WHERE notes IS NOT NULL)"));
    }

    [Fact]
    public async Task AWorkoutDeletedOnThePhoneDoesNotComeBack()
    {
        _ = await FillLocalAsync(BackupHistory.StrengthId, notes: "Deleted here", revision: 1);
        _ = await _phone.Store().UpdateAsync("delete", static unit =>
        {
            unit.Delete(new WorkoutTombstone(BackupHistory.StrengthId, 2, BackupHistory.Start));
            return true;
        }, TestContext.Current.CancellationToken);

        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), RestoreMode.Merge);

        Assert.Equal(0, _phone.Database.Scalar($"SELECT count(*) FROM workout_session WHERE id = '{BackupHistory.StrengthId}'"));
    }

    [Fact]
    public async Task ANewerDeletionInTheFileDeletesTheLocalWorkoutWithItsLedger()
    {
        _ = await FillLocalAsync(BackupHistory.DeletedId, notes: "Old copy", revision: 1, withLedger: true);

        await _phone.RestoreAsync(await BackupFiles.ExportFixtureAsync(), RestoreMode.Merge);

        Assert.Equal(0, _phone.Database.Scalar($"SELECT count(*) FROM workout_session WHERE id = '{BackupHistory.DeletedId}'"));
        Assert.Equal(0, _phone.Database.Scalar($"SELECT count(*) FROM heart_rate_entry WHERE session_id = '{BackupHistory.DeletedId}'"));
        Assert.Equal(2, _phone.Database.Scalar($"SELECT revision FROM workout_tombstone WHERE session_id = '{BackupHistory.DeletedId}'"));
    }

    public void Dispose()
    {
        _phone.Dispose();
    }

    private Task<bool> FillLocalAsync(Guid id, string notes, long revision = 1, bool withLedger = false)
    {
        return _phone.Store().UpdateAsync("fill local", unit =>
        {
            WorkoutSession fixture = FixtureWorkouts.Strength(id, revision);
            WorkoutSession local = WorkoutSession.Restore(
                id,
                WorkoutSessionState.Completed,
                fixture.ActivePeriods,
                fixture.Activities,
                rest: null,
                new SessionMetadata(revision, notes, fixture.UtcOffset));
            unit.Save(local);
            if (withLedger)
            {
                foreach (HeartRateEntry entry in FixtureWorkouts.Ledger())
                {
                    unit.AppendHeartRate(id, entry);
                }
            }

            return true;
        }, TestContext.Current.CancellationToken);
    }
}
