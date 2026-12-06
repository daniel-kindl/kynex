using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Microsoft.Extensions.Logging;

namespace Kynex.Android.Platform;

/// <summary>
/// The updater of the process and its lifecycle: the start, the checks on resume and the cancel. A failure of the updater
/// never stops the workout app: then <see cref="Center"/> is null and Home shows no update entry.
/// </summary>
internal static partial class UpdateHost
{
    private static readonly Lazy<UpdateParts?> s_parts = new(Create);
    private static readonly ILogger s_logger = new AndroidLogger<UpdateCenter>();
    private static int s_started;

    /// <summary>Gets the updater of the process, or null when it could not start.</summary>
    public static UpdateCenter? Center => s_parts.Value?.Center;

    /// <summary>Gets the download log, or null when the updater could not start.</summary>
    public static UpdateDownloadLog? Log => s_parts.Value?.Log;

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

    private static UpdateParts? Create()
    {
        try
        {
            return UpdateComposition.Create();
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or UpdateStateException)
        {
            OnHostFailed("start", exception);
            return null;
        }
    }

    [LoggerMessage(EventId = 69, EventName = "UpdateHostFailed", Level = LogLevel.Error, Message = "Updater {Operation} failed: {ExceptionType}")]
    private static partial void HostFailed(ILogger logger, string operation, string exceptionType);
}
