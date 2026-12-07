using System;
using System.IO;
using System.Net.Http;
using Android.Content;
using Android.OS;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Storage;
using Kynex.Infrastructure.Updates;

namespace Kynex.Android.Platform;

/// <summary>
/// The composition of the updater: the GitHub sources, the update state file, the download folder in the no-backup
/// files folder, the preferences, the job scheduler and the notifier. The parts live as long as the process.
/// </summary>
internal static class UpdateComposition
{
    private static HttpMessageHandler? s_releaseHandler;
    private static HttpMessageHandler? s_apkHandler;
    private static GitHubReleaseSource? s_releases;
    private static GitHubApkSource? s_apks;
    private static UpdateChecker? s_checker;
    private static UpdateDownloader? s_downloader;
    private static UpdateCenter? s_center;

    /// <summary>Creates the updater of the process.</summary>
    /// <returns>The updater and its log.</returns>
    /// <exception cref="InvalidOperationException">A folder of the app is not available.</exception>
    /// <exception cref="UpdateStateException">The update state file cannot open.</exception>
    public static UpdateParts Create()
    {
        Context context = global::Android.App.Application.Context;
        string files = context.FilesDir?.AbsolutePath ?? throw new InvalidOperationException("The app files folder is not available.");
        string noBackup = context.NoBackupFilesDir?.AbsolutePath ?? throw new InvalidOperationException("The no-backup files folder is not available.");
        UpdateTrust trust = UpdateTrust.Production;
        s_releaseHandler = GitHubReleaseSource.CreateHandler();
        s_apkHandler = GitHubApkSource.CreateHandler();
        UpdateDownloadLog log = new(new AndroidLogger<UpdateDownloadLog>());
        s_releases = new GitHubReleaseSource(s_releaseHandler, trust, TimeProvider.System);
        s_apks = new GitHubApkSource(s_apkHandler, trust, TimeProvider.System);
        s_checker = new UpdateChecker(
            trust,
            s_releases,
            SqliteUpdateStateStore.Open(Path.Combine(files, "update-state.db")),
            new Ed25519MetadataVerifier(),
            TimeProvider.System,
            new UpdateCheckLog(new AndroidLogger<UpdateCheckLog>()));
        FileUpdateDownloadStore downloads = new(Path.Combine(noBackup, "updates"), FreeBytes);
        s_downloader = new UpdateDownloader(s_apks, downloads, TimeProvider.System, log);
        s_center = new UpdateCenter(
            s_checker,
            s_downloader,
            new FileUpdatePreferencesStore(Path.Combine(noBackup, "update-preferences.json")),
            new JobTransferScheduler(context),
            new UpdateNotifier(context, AppHost.NotificationAccess),
            log,
            InstalledApp.ReadAsync)
        {
            // The guard checks the open workout in the store, and the free space for the snapshot of the next start.
            Installation = new InstallPorts(
                new StoreWorkoutProbe(static () => AppHost.Store),
                new PendingApkInspector(context, downloads.VerifiedPath),
                new PackageInstallerAccess(context, downloads.VerifiedPath),
                () => MigrationRecovery.RequiredBytes(StoreRecoveryHost.DatabasePath)),
        };
        return new UpdateParts(s_center, log);
    }

    private static long FreeBytes(string path)
    {
        using StatFs stats = new(path);
        return stats.AvailableBytes;
    }
}
