using System;
using System.IO;
using System.Threading;
using Kynex.App;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Backup;
using Kynex.Infrastructure.Storage;

namespace Kynex.Android.Platform;

/// <summary>
/// The backup of the process: the commands on the workout store, the system document picker, and the checks at the
/// launch. The work files are in the no-backup folder, which Android never copies.
/// </summary>
internal static class BackupHost
{
    private const string WORK_FOLDER = "backup";
    private static BackupCommands? s_commands;

    /// <summary>Gets the backup log.</summary>
    public static BackupLog Log { get; } = new(new AndroidLogger<BackupLog>());

    /// <summary>
    /// Finishes or rolls back a restore that an earlier process did not end. It runs before each other part of the app
    /// reads the store, and it is short when no restore was in progress.
    /// </summary>
    /// <param name="store">The workout store.</param>
    public static void CheckAtLaunch(SqliteWorkoutStore store)
    {
        _ = Commands(store).RecoverAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <summary>Creates the backup services of the app.</summary>
    /// <param name="store">The workout store.</param>
    /// <returns>The services.</returns>
    public static BackupServices Create(SqliteWorkoutStore store)
    {
        return new BackupServices(Commands(store), new StorageBackupFiles());
    }

    private static BackupCommands Commands(SqliteWorkoutStore store)
    {
        return s_commands ??= new BackupCommands(new SqliteBackupStore(store, Path.Combine(NoBackupFolder(), WORK_FOLDER)), Log, TimeProvider.System);
    }

    private static string NoBackupFolder()
    {
        return global::Android.App.Application.Context.NoBackupFilesDir?.AbsolutePath
            ?? throw new InvalidOperationException("The no-backup files folder is not available.");
    }
}
