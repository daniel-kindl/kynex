using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Backup;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>
/// The oracle for the removal of the weekly schedule: two backup files that a build with the schedule wrote, one plain
/// and one with a password. Both still restore, and the restore gives exactly the data that is in the file.
/// </summary>
public sealed class ScheduleEraBackupTests : IDisposable
{
    private const string PASSWORD = "correct horse battery";
    private readonly RestoreHarness _phone = new();

    public static TheoryData<string, string?, RestoreMode> Cases { get; } = new()
    {
        { "schedule-era-plain.kynexbackup", null, RestoreMode.Merge },
        { "schedule-era-plain.kynexbackup", null, RestoreMode.Replace },
        { "schedule-era-encrypted.kynexbackup", PASSWORD, RestoreMode.Merge },
        { "schedule-era-encrypted.kynexbackup", PASSWORD, RestoreMode.Replace },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task AnOldBackupRestoresExactlyTheDataOfTheFile(string name, string? password, RestoreMode mode)
    {
        byte[] file = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", name), TestContext.Current.CancellationToken);

        await RestoreAsync(file, password, mode);

        AssertWorkouts();
        AssertLibrary();
        AssertSettings();
    }

    public void Dispose()
    {
        _phone.Dispose();
    }

    private async Task RestoreAsync(byte[] file, string? password, RestoreMode mode)
    {
        SqliteBackupStore backup = _phone.Backup();
        StagedBackup staged = await backup.StageAsync(new MemoryStream(file), TestContext.Current.CancellationToken).ConfigureAwait(false);
        BackupContents contents = await backup.OpenAsync(staged, password, TestContext.Current.CancellationToken).ConfigureAwait(false);
        HistoryDigest local = await backup.ReadLocalAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        RestorePreview preview = RestorePlanner.Preview(contents.Digest, local, mode);
        Assert.Empty(preview.Conflicts);
        await backup.RestoreAsync(staged, RestorePlanner.Resolve(preview, new Dictionary<RecordKey, ConflictChoice>()), RestoreHarness.RestoredAt, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private void AssertWorkouts()
    {
        TemporaryDatabase database = _phone.Database;
        Assert.Equal(3, database.Scalar("SELECT count(*) FROM workout_session WHERE state = 'completed'"));
        Assert.Equal(3, database.Scalar("SELECT count(*) FROM workout_session"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM workout_session WHERE notes = 'Third workout'"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM workout_session WHERE notes = 'Felt strong' AND revision = 3 AND utc_offset_minutes = 60"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM workout_session WHERE notes IS NULL AND revision = 1 AND utc_offset_minutes = -300"));

        // Two strength workouts with five sets each, one set of each is a warm-up.
        Assert.Equal(10, database.Scalar("SELECT count(*) FROM working_set"));
        Assert.Equal(2, database.Scalar("SELECT count(*) FROM working_set WHERE warmup = 1"));
        Assert.Equal(4, database.Scalar("SELECT count(*) FROM working_set WHERE weight_kilograms = '82.5' AND repetitions = 5"));
        Assert.Equal(2, database.Scalar("SELECT count(*) FROM working_set WHERE weight_kilograms = '40' AND repetitions = 10 AND warmup = 1"));
        Assert.Equal(2, database.Scalar("SELECT count(*) FROM working_set WHERE duration_seconds = 60"));
        Assert.Equal(6, database.Scalar("SELECT count(*) FROM session_activity"));
        Assert.Equal(4, database.Scalar("SELECT count(*) FROM session_target"));

        // One cycling activity with a distance, a resistance and heart rates.
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM session_cardio"));
        Assert.Equal(1, database.Scalar(
            "SELECT count(*) FROM session_cardio WHERE cardio_type = 'indoor-cycling' AND distance_metres = 12400 AND resistance_level = 6 "
            + "AND average_heart_rate_bpm = 142 AND peak_heart_rate_bpm = 171"));

        Assert.Equal(8, database.Scalar("SELECT count(*) FROM heart_rate_entry"));
        Assert.Equal(3, database.Scalar("SELECT count(*) FROM heart_rate_entry WHERE kind = 'sample'"));
        Assert.Equal(121 + 135 + 150, database.Scalar("SELECT sum(beats_per_minute) FROM heart_rate_entry"));
        Assert.Equal(2, database.Scalar("SELECT count(*) FROM heart_rate_sensor"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM workout_tombstone"));
    }

    private void AssertLibrary()
    {
        TemporaryDatabase database = _phone.Database;
        Assert.Equal(2, database.Scalar("SELECT count(*) FROM custom_exercise"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM custom_exercise WHERE name = 'Landmine press' AND archived = 0"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM custom_exercise WHERE name = 'Old curl' AND archived = 1"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM routine"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM routine WHERE name = 'Push day'"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM routine_activity WHERE rest_seconds = 180"));
        Assert.Equal(2, database.Scalar("SELECT count(*) FROM routine_target"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM routine_cardio WHERE cardio_type = 'indoor-cycling'"));
    }

    private void AssertSettings()
    {
        TemporaryDatabase database = _phone.Database;
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM display_setting WHERE weight_unit = 'lb' AND distance_unit = 'mi'"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM training_setting WHERE rest_seconds = 100"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM exercise_rest WHERE rest_seconds = 150"));
        Assert.Equal(1, database.Scalar("SELECT count(*) FROM heart_rate_zone_setting WHERE age = 35 AND maximum_bpm IS NULL"));
        Assert.Equal(2, database.Scalar("SELECT count(*) FROM favorite_exercise"));
    }
}
