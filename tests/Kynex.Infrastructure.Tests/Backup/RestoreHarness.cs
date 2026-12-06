using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Backup;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>A phone that gets a restore: a store, its work folder and the steps of the restore flow.</summary>
internal sealed class RestoreHarness : IDisposable
{
    public static readonly DateTimeOffset RestoredAt = new(2026, 4, 1, 9, 0, 0, TimeSpan.Zero);

    public TemporaryDatabase Database { get; } = new();

    public string WorkFolder => Path.Combine(Path.GetDirectoryName(Database.Path)!, "backup-work");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public SqliteWorkoutStore Store()
    {
        return BackupFiles.Open(Database);
    }

    public SqliteBackupStore Backup(Func<RestoreStage, RestoreFault>? fault = null)
    {
        return new SqliteBackupStore(Store(), WorkFolder, BackupLimits.Default, fault ?? (static _ => RestoreFault.None));
    }

    public static async Task<(StagedBackup Staged, RestorePreview Preview)> PreviewAsync(SqliteBackupStore backup, byte[] file, RestoreMode mode)
    {
        StagedBackup staged = await backup.StageAsync(new MemoryStream(file), Cancel).ConfigureAwait(false);
        BackupContents contents = await backup.OpenAsync(staged, password: null, Cancel).ConfigureAwait(false);
        HistoryDigest local = await backup.ReadLocalAsync(Cancel).ConfigureAwait(false);
        return (staged, RestorePlanner.Preview(contents.Digest, local, mode));
    }

    public async Task RestoreAsync(byte[] file, RestoreMode mode, ConflictChoice? choice = null, Func<RestoreStage, RestoreFault>? fault = null)
    {
        SqliteBackupStore backup = Backup(fault);
        (StagedBackup staged, RestorePreview preview) = await PreviewAsync(backup, file, mode).ConfigureAwait(false);
        Dictionary<RecordKey, ConflictChoice> choices = [];
        foreach (RestoreItem conflict in preview.Conflicts)
        {
            choices[conflict.Key] = choice ?? throw new InvalidOperationException("The test gave no choice for a conflict.");
        }

        await backup.RestoreAsync(staged, RestorePlanner.Resolve(preview, choices), RestoredAt, Cancel).ConfigureAwait(false);
    }

    public static async Task RestoreIntoAsync(SqliteWorkoutStore store, byte[] file, RestoreMode mode)
    {
        SqliteBackupStore backup = BackupFiles.Backup(store);
        (StagedBackup staged, RestorePreview preview) = await PreviewAsync(backup, file, mode).ConfigureAwait(false);
        await backup.RestoreAsync(staged, RestorePlanner.Resolve(preview, new Dictionary<RecordKey, ConflictChoice>()), RestoredAt, Cancel).ConfigureAwait(false);
    }

    public async Task<HistoryDigest> DigestAsync()
    {
        return await Backup().ReadLocalAsync(Cancel).ConfigureAwait(false);
    }

    public string Dump()
    {
        return Database.Dump(
            "workout_session", "session_active_period", "session_activity", "working_set", "session_target", "session_cardio",
            "heart_rate_entry", "heart_rate_sensor", "session_zone_view", "workout_tombstone", "routine", "routine_activity",
            "custom_exercise", "favorite_exercise", "exercise_rest", "training_setting", "display_setting", "heart_rate_zone_setting",
            "schedule_assignment", "schedule_skip", "schedule_setting", "restore_marker");
    }

    public void Dispose()
    {
        Database.Dispose();
    }
}
