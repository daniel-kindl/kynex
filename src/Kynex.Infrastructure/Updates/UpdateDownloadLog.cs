using System;
using Kynex.Core.Updates;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// The log events of the update downloads: retries, restarts, results, refusals, cleanups, the recovery at the app start,
/// the start and stop of the download job, and the installation failures and handoffs. An event has the release tag and categories. It has no URL, no entity
/// tag, no path and no exception text.
/// </summary>
/// <param name="logger">The logger.</param>
public sealed partial class UpdateDownloadLog(ILogger<UpdateDownloadLog> logger) : IUpdateDownloadListener
{
    private readonly ILogger _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc/>
    public void OnRetry(DownloadRetry retry)
    {
        ArgumentNullException.ThrowIfNull(retry);
        Retry(_logger, retry.Tag, retry.Attempt, retry.Category, (long)retry.Delay.TotalSeconds);
    }

    /// <inheritdoc/>
    public void OnRestart(string tag, DownloadRestart reason)
    {
        Restarted(_logger, tag, reason);
    }

    /// <inheritdoc/>
    public void OnFinished(string tag, DownloadResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        LogLevel level = result.Failure switch
        {
            DownloadFailure.None => LogLevel.Information,
            DownloadFailure.SizeMismatch or DownloadFailure.HashMismatch or DownloadFailure.StorageFailed => LogLevel.Error,
            DownloadFailure.LowStorage or DownloadFailure.Offline or DownloadFailure.RateLimited or DownloadFailure.ServerError
                or DownloadFailure.ClientError or DownloadFailure.InvalidResponse or DownloadFailure.NotConfigured
                or DownloadFailure.NoCandidate or DownloadFailure.RevocationNotFresh or DownloadFailure.CandidateChanged
                or DownloadFailure.CheckFailed or DownloadFailure.NotScheduled => LogLevel.Warning,
            _ => LogLevel.Warning,
        };
        Finished(_logger, level, tag, result.Outcome, result.Failure, result.Bytes);
    }

    /// <inheritdoc/>
    public void OnRefused(string? tag, DownloadFailure reason)
    {
        LogLevel level = reason == DownloadFailure.NotScheduled ? LogLevel.Warning : LogLevel.Information;
        Refused(_logger, level, tag, reason);
    }

    /// <inheritdoc/>
    public void OnCleanedUp(string? tag, CleanupReason reason)
    {
        CleanedUp(_logger, tag, reason);
    }

    /// <inheritdoc/>
    public void OnRecovered(string? tag, TransferRecovery recovery)
    {
        LogLevel level = recovery == TransferRecovery.NotRescheduled ? LogLevel.Warning : LogLevel.Information;
        Recovered(_logger, level, tag, recovery);
    }

    /// <inheritdoc/>
    public void OnInstallFailed(string? tag, InstallFailure reason)
    {
        LogLevel level = reason switch
        {
            InstallFailure.WorkoutOpen or InstallFailure.PermissionNeeded or InstallFailure.Cancelled or InstallFailure.NotReady
                or InstallFailure.NotAvailable or InstallFailure.None => LogLevel.Information,
            InstallFailure.FileChanged or InstallFailure.ApkUnreadable or InstallFailure.PackageMismatch or InstallFailure.VersionMismatch
                or InstallFailure.SignerMismatch or InstallFailure.InstallerFailed or InstallFailure.StorageFailed => LogLevel.Error,
            InstallFailure.NotConfigured or InstallFailure.CheckFailed or InstallFailure.RevocationNotFresh or InstallFailure.NoCandidate
                or InstallFailure.CandidateChanged or InstallFailure.LowStorage => LogLevel.Warning,
            _ => LogLevel.Warning,
        };
        InstallFailed(_logger, level, tag, reason);
    }

    /// <inheritdoc/>
    public void OnInstallHandedOff(string tag)
    {
        InstallHandedOff(_logger, tag);
    }

    /// <summary>Logs the start of the download job.</summary>
    public void OnJobStarted()
    {
        JobStarted(_logger);
    }

    /// <summary>Logs a stop of the download job by Android or by the user.</summary>
    /// <param name="stopReason">The name of the stop reason that Android gives.</param>
    public void OnJobStopped(string stopReason)
    {
        JobStopped(_logger, stopReason);
    }

    [LoggerMessage(EventId = 64, EventName = "UpdateDownloadRetry", Level = LogLevel.Debug, Message = "Download of {Tag} attempt {Attempt} failed: {Category}, retry in {DelaySeconds} s")]
    private static partial void Retry(ILogger logger, string tag, int attempt, RetryCategory category, long delaySeconds);

    [LoggerMessage(EventId = 65, EventName = "UpdateDownloadRestarted", Level = LogLevel.Warning, Message = "Download of {Tag} started again: {Reason}")]
    private static partial void Restarted(ILogger logger, string tag, DownloadRestart reason);

    [LoggerMessage(EventId = 66, EventName = "UpdateDownloadFinished", Message = "Download of {Tag} finished: {Outcome}, failure {Failure}, {Bytes} bytes")]
    private static partial void Finished(ILogger logger, LogLevel level, string tag, DownloadOutcome outcome, DownloadFailure failure, long bytes);

    [LoggerMessage(EventId = 67, EventName = "UpdateDownloadRefused", Message = "Download of {Tag} refused: {Reason}")]
    private static partial void Refused(ILogger logger, LogLevel level, string? tag, DownloadFailure reason);

    [LoggerMessage(EventId = 68, EventName = "UpdateDownloadCleanedUp", Level = LogLevel.Information, Message = "Download files of {Tag} removed: {Reason}")]
    private static partial void CleanedUp(ILogger logger, string? tag, CleanupReason reason);

    [LoggerMessage(EventId = 70, EventName = "UpdateTransferRecovered", Message = "Download of {Tag} found at the app start: {Recovery}")]
    private static partial void Recovered(ILogger logger, LogLevel level, string? tag, TransferRecovery recovery);

    [LoggerMessage(EventId = 90, EventName = "UpdateInstallFailed", Message = "Installation of {Tag} not started or not completed: {Reason}")]
    private static partial void InstallFailed(ILogger logger, LogLevel level, string? tag, InstallFailure reason);

    [LoggerMessage(EventId = 91, EventName = "UpdateInstallHandedOff", Level = LogLevel.Information, Message = "Installation of {Tag} handed to the Android installer")]
    private static partial void InstallHandedOff(ILogger logger, string tag);

    [LoggerMessage(EventId = 71, EventName = "UpdateTransferJobStarted", Level = LogLevel.Information, Message = "Download job started")]
    private static partial void JobStarted(ILogger logger);

    [LoggerMessage(EventId = 72, EventName = "UpdateTransferJobStopped", Level = LogLevel.Warning, Message = "Download job stopped: {StopReason}")]
    private static partial void JobStopped(ILogger logger, string stopReason);
}
