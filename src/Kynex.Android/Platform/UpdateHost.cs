using System;
using System.IO;
using System.Net.Http;
using Kynex.Core.Training;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Microsoft.Extensions.Logging;
using Xamarin.Android.Net;

namespace Kynex.Android.Platform;

/// <summary>
/// The updater of the process (R20 to R23): GitHub over HTTPS, the APK in the cache folder of the app and the Android
/// installer. A failure of the updater never stops the workout app: then Settings shows no Updates group.
/// </summary>
internal static partial class UpdateHost
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);
    private static readonly ILogger s_logger = new AndroidLogger<Updater>();

    /// <summary>Gets the HTTP handler of the updater. The process owns it until the process ends.</summary>
    private static AndroidMessageHandler? Handler { get; set; }

    /// <summary>Gets the HTTP client of the updater. The process owns it until the process ends.</summary>
    private static HttpClient? Client { get; set; }

    /// <summary>Gets the updater of the process, or null before the app created it or when it could not start.</summary>
    public static Updater? Updater { get; private set; }

    /// <summary>
    /// Creates the updater of the process and removes an APK that an earlier process left, for example after an update
    /// that replaced the app.
    /// </summary>
    /// <param name="sessions">The workout session commands, so an install never ends an open workout.</param>
    /// <param name="version">The installed version, for the User-Agent header.</param>
    /// <returns>The updater, or null when it could not start.</returns>
    public static Updater? Create(WorkoutSessionCommands sessions, string version)
    {
        try
        {
            AndroidUpdateDevice device = new(global::Android.App.Application.Context);
            File.Delete(device.ApkPath);

            // One client for the process. It follows no redirect, so the source checks each address first (R23). The
            // download reads its body after the headers, so the timeout covers the wait for an answer, not the download.
            // The Android handler uses the TLS and certificate checks of the platform.
            Handler ??= new AndroidMessageHandler { AllowAutoRedirect = false };
            Client ??= new HttpClient(Handler, disposeHandler: false) { Timeout = s_timeout };
            GitHubUpdateSource github = new(Client, version);
            Updater = new Updater(github, github, device, new SessionWorkoutProbe(sessions));
            return Updater;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or Java.Lang.Exception)
        {
            OnHostFailed("start", exception);
            return null;
        }
    }

    /// <summary>Logs a failure of the Android part of the updater. The event has the operation and the exception type only.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="exception">The failure.</param>
    public static void OnHostFailed(string operation, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        HostFailed(s_logger, operation, exception.GetType().Name);
    }

    [LoggerMessage(EventId = 90, EventName = "UpdateHostFailed", Level = LogLevel.Warning, Message = "Updater {Operation} failed: {ExceptionType}")]
    private static partial void HostFailed(ILogger logger, string operation, string exceptionType);
}
