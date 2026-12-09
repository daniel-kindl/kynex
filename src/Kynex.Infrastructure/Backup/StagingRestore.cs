using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// Restores a backup file through a staging copy (BK-001 step 7). The order keeps the previous state through each failure
/// and each interruption:
/// a snapshot of the live file; a staging copy that gets the restore, its marker and a check; a durable pending marker;
/// one copy of the staging copy into the live file, which SQLite commits as one transaction; a check of the live file.
/// A failed check puts the snapshot back. At the next launch, <see cref="Recover"/> compares the pending marker with the
/// marker in the live file.
/// </summary>
/// <param name="livePath">The path of the live database file.</param>
/// <param name="files">The work files.</param>
/// <param name="fault">What a test does at each stage. The app always goes on.</param>
internal sealed class StagingRestore(string livePath, RestoreFiles files, Func<RestoreStage, RestoreFault> fault)
{
    /// <summary>Runs a restore. The caller holds the exclusive gate of the store.</summary>
    /// <param name="archive">The path of the validated ZIP file.</param>
    /// <param name="plan">The resolved plan.</param>
    /// <param name="now">The time of the restore.</param>
    /// <param name="limits">The limits of the file.</param>
    /// <exception cref="BackupException">A workout is open, the phone changed after the preview, or the restore failed. The local data did not change.</exception>
    public void Run(string archive, RestorePlan plan, DateTimeOffset now, BackupLimits limits)
    {
        CheckLive(plan);
        files.Prepare();
        files.DeleteRestoreFiles();
        Guid restoreId = Guid.NewGuid();
        try
        {
            Copy(livePath, files.Snapshot);
            if (Stops(RestoreStage.Snapshot))
            {
                return;
            }

            Copy(livePath, files.Staging);
            Stage(archive, plan, now, limits, restoreId);
            if (Stops(RestoreStage.Staging))
            {
                return;
            }

            files.WritePending(restoreId);
            if (Stops(RestoreStage.Pending))
            {
                return;
            }
        }
        catch
        {
            files.DeleteRestoreFiles();
            throw;
        }

        Commit(restoreId);
    }

    /// <summary>Finishes or rolls back a restore that the process did not end. The caller holds the exclusive gate.</summary>
    /// <returns>What the check found.</returns>
    public RestoreRecovery Recover()
    {
        Guid? pending = files.ReadPending();
        if (pending is null)
        {
            files.DeleteAll();
            return RestoreRecovery.None;
        }

        (Guid? marker, bool sound) = ReadLive();
        RestoreRecovery outcome = (marker == pending, sound) switch
        {
            (true, true) => RestoreRecovery.Completed,
            (true, false) => RestoreRecovery.RolledBack,
            _ => RestoreRecovery.NotApplied,
        };
        if (!sound && File.Exists(files.Snapshot))
        {
            Copy(files.Snapshot, livePath);
        }

        files.DeleteAll();
        return outcome;
    }

    private static SqliteConnection Open(string path)
    {
        SqliteConnection connection = new(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
        }.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA synchronous = FULL;";
        _ = command.ExecuteNonQuery();
        return connection;
    }

    private static void Copy(string from, string to)
    {
        using SqliteConnection source = Open(from);
        using SqliteConnection destination = Open(to);
        source.BackupDatabase(destination);
    }

    private static RestoreRows Rows(SqliteConnection connection, SqliteTransaction transaction)
    {
        return new RestoreRows(() =>
        {
            SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            return command;
        });
    }

    private void CheckLive(RestorePlan plan)
    {
        using SqliteConnection live = Open(livePath);
        using SqliteTransaction transaction = live.BeginTransaction(deferred: true);
        if (new SqliteSessionUnit(live, transaction).FindOpen() is not null)
        {
            throw new BackupException(BackupFailure.WorkoutOpen, "A workout is open.");
        }

        if (!plan.Local.Matches(LocalDigest.Read(live, transaction)))
        {
            throw new BackupException(BackupFailure.Changed, "The local data changed after the preview.");
        }
    }

    private void Stage(string archive, RestorePlan plan, DateTimeOffset now, BackupLimits limits, Guid restoreId)
    {
        using SqliteConnection staging = Open(files.Staging);
        RestoreExpectation expected = new();
        using (SqliteTransaction transaction = staging.BeginTransaction())
        {
            SqliteSessionUnit unit = new(staging, transaction);
            RestoreRows rows = Rows(staging, transaction);
            rows.ClearHeartRateSummaries();
            Dictionary<RecordKey, RestoreStep> steps = plan.Steps.ToDictionary(static step => step.Key);
            using FileStream file = new(archive, FileMode.Open, FileAccess.Read, FileShare.Read);
            using BackupReader reader = BackupReader.Open(file, limits);
            new LibraryRestore(unit, rows, steps, expected).Apply(reader.Library);
            WorkoutRestore workouts = new(unit, rows, steps, expected, now);
            workouts.ApplyLocal(reader.Library.Tombstones);
            foreach (BackupWorkout workout in reader.ReadWorkouts())
            {
                workouts.Apply(workout);
            }

            rows.WriteMarker(restoreId, plan.Mode == RestoreMode.Replace ? "replace" : "merge", now);
            transaction.Commit();
        }

        using SqliteTransaction check = staging.BeginTransaction(deferred: true);
        if (!Rows(staging, check).IsSound() || !expected.IsMetBy(LocalDigest.Read(staging, check)))
        {
            throw new BackupException(BackupFailure.StoreFailed, "The staging copy did not pass its check.");
        }
    }

    private void Commit(Guid restoreId)
    {
        try
        {
            Copy(files.Staging, livePath);
            if (Stops(RestoreStage.Copy))
            {
                return;
            }

            (Guid? marker, bool sound) = ReadLive();
            if (marker != restoreId || !sound)
            {
                throw new BackupException(BackupFailure.StoreFailed, "The live file did not pass its check after the copy.");
            }

            if (Stops(RestoreStage.Live))
            {
                return;
            }
        }
        catch (Exception exception) when (exception is SqliteException or IOException or BackupException)
        {
            Copy(files.Snapshot, livePath);
            files.DeleteRestoreFiles();
            throw new BackupException(BackupFailure.StoreFailed, "The restore failed after the copy. Kynex put back the data from before the restore.", exception);
        }

        files.DeleteRestoreFiles();
    }

    private (Guid? Marker, bool Sound) ReadLive()
    {
        using SqliteConnection live = Open(livePath);
        using SqliteTransaction transaction = live.BeginTransaction(deferred: true);
        RestoreRows rows = Rows(live, transaction);
        return (rows.ReadMarker(), rows.IsSound());
    }

    private bool Stops(RestoreStage stage)
    {
        return fault(stage) switch
        {
            RestoreFault.None => false,
            RestoreFault.Stop => true,
            RestoreFault.Fail => throw new IOException("A test made the restore fail."),
            _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "The fault is not defined."),
        };
    }
}
