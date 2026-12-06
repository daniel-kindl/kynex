using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.OS;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Microsoft.Extensions.Logging;

namespace Kynex.Android.Platform;

/// <summary>
/// The composition of the updater: the GitHub sources, the update state file, the download folder in the no-backup
/// files folder, the preferences, the job scheduler and the notifier. A failure of the updater never stops the workout
/// app: then <see cref="Center"/> is null and Home shows no update entry.
/// </summary>
internal static partial class UpdateHost
{
    private static readonly Lazy<UpdateCenter?> s_center = new(Create);
    private static readonly ILogger s_logger = new AndroidLogger<UpdateCenter>();
    private static int s_started;
    private static HttpMessageHandler? s_releaseHandler;
    private static HttpMessageHandler? s_apkHandler;
    private static GitHubReleaseSource? s_releases;
    private static GitHubApkSource? s_apks;
    private static UpdateChecker? s_checker;
    private static UpdateDownloader? s_downloader;

    /// <summary>Gets the updater of the process, or null when it could not start.</summary>
    public static UpdateCenter? Center => s_center.Value;

    /// <summary>
    /// Runs the first start of the updater once per process, then a scheduled check on each resume. The checker runs a
    /// scheduled check only when it is due. A check never starts a download.
    /// </summary>
    public static void OnResumed()
    {
        if (Center is not { } center)
        {
            return;
        }

        bool first = Interlocked.Exchange(ref s_started, 1) == 0;
        _ = Task.Run(() => RunAsync(first ? center.StartAsync(CancellationToken.None) : center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None)));
    }

    /// <summary>Cancels the download at the request of the user and removes its files.</summary>
    /// <returns>A task that completes after the removal.</returns>
    public static Task CancelAsync()
    {
        return Center is { } center ? RunAsync(center.CancelDownloadAsync(CancellationToken.None)) : Task.CompletedTask;
    }

    /// <summary>Logs a failure of the host part of the updater. The event has the operation and the exception type only.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="exception">The failure.</param>
    public static void OnHostFailed(string operation, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        HostFailed(s_logger, operation, exception.GetType().Name);
    }

    private static async Task RunAsync(Task work)
    {
        try
        {
            await work.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or UpdateStateException or Java.Lang.Exception)
        {
            OnHostFailed("check", exception);
        }
    }

    private static UpdateCenter? Create()
    {
        try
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
            s_downloader = new UpdateDownloader(
                s_apks,
                new FileUpdateDownloadStore(Path.Combine(noBackup, "updates"), FreeBytes),
                TimeProvider.System,
                log);
            return new UpdateCenter(
                s_checker,
                s_downloader,
                new FileUpdatePreferencesStore(Path.Combine(noBackup, "update-preferences.json")),
                new JobTransferScheduler(context),
                new UpdateNotifier(context),
                log,
                InstalledApp.ReadAsync);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or UpdateStateException)
        {
            OnHostFailed("start", exception);
            return null;
        }
    }

    private static long FreeBytes(string path)
    {
        using StatFs stats = new(path);
        return stats.AvailableBytes;
    }

    [LoggerMessage(EventId = 69, EventName = "UpdateHostFailed", Level = LogLevel.Error, Message = "Updater {Operation} failed: {ExceptionType}")]
    private static partial void HostFailed(ILogger logger, string operation, string exceptionType);
}
