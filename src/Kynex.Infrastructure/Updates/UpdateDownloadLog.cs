using System;
using Kynex.Core.Updates;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// The log events of the update downloads: retries, restarts, results, refusals and cleanups. An event has the release
/// tag and categories. It has no URL, no entity tag, no path and no exception text.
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

    [LoggerMessage(EventId = 64, EventName = "UpdateDownloadRetry", Level = LogLevel.Information, Message = "Download of {Tag} attempt {Attempt} failed: {Category}, retry in {DelaySeconds} s")]
    private static partial void Retry(ILogger logger, string tag, int attempt, RetryCategory category, long delaySeconds);

    [LoggerMessage(EventId = 65, EventName = "UpdateDownloadRestarted", Level = LogLevel.Warning, Message = "Download of {Tag} started again: {Reason}")]
    private static partial void Restarted(ILogger logger, string tag, DownloadRestart reason);

    [LoggerMessage(EventId = 66, EventName = "UpdateDownloadFinished", Message = "Download of {Tag} finished: {Outcome}, failure {Failure}, {Bytes} bytes")]
    private static partial void Finished(ILogger logger, LogLevel level, string tag, DownloadOutcome outcome, DownloadFailure failure, long bytes);

    [LoggerMessage(EventId = 67, EventName = "UpdateDownloadRefused", Message = "Download of {Tag} refused: {Reason}")]
    private static partial void Refused(ILogger logger, LogLevel level, string? tag, DownloadFailure reason);

    [LoggerMessage(EventId = 68, EventName = "UpdateDownloadCleanedUp", Level = LogLevel.Information, Message = "Download files of {Tag} removed: {Reason}")]
    private static partial void CleanedUp(ILogger logger, string? tag, CleanupReason reason);
}
