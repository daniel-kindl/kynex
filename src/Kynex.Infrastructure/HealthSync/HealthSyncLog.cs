using System;
using Kynex.Core.HealthSync;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.HealthSync;

/// <summary>
/// Writes the outcomes of the Health Connect sync to the log: the permission state, the retry outcomes, the terminal
/// failure categories, the resyncs and the run counts. No event holds a record ID, a workout ID, a package, an app name,
/// a time of a workout or a health value (R-036).
/// </summary>
/// <param name="logger">The logger.</param>
public sealed partial class HealthSyncLog(ILogger<HealthSyncLog> logger) : IHealthSyncListener
{
    private readonly ILogger<HealthSyncLog> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc/>
    public void OnAccessChanged(HealthAccess access)
    {
        ArgumentNullException.ThrowIfNull(access);
        AccessChanged(_logger, access.IsAvailable, access.Granted);
    }

    /// <inheritdoc/>
    public void OnAttemptFailed(HealthQueueOperation operation, int attempt, HealthFailure failure, TimeSpan retryIn)
    {
        // A designed recovery: the queue keeps the change and the sync tries it again. The run summary has the state.
        AttemptFailed(_logger, operation, attempt, failure, (long)retryIn.TotalSeconds);
    }

    /// <inheritdoc/>
    public void OnRetrySucceeded(HealthQueueOperation operation, int failedAttempts)
    {
        RetrySucceeded(_logger, operation, failedAttempts);
    }

    /// <inheritdoc/>
    public void OnTerminalFailure(HealthQueueOperation operation, int attempts, HealthFailure failure)
    {
        TerminalFailure(_logger, operation, attempts, failure);
    }

    /// <inheritdoc/>
    public void OnImportFailed(int attempt, HealthFailure failure, TimeSpan retryIn)
    {
        ImportFailed(_logger, attempt, failure, (long)retryIn.TotalSeconds);
    }

    /// <inheritdoc/>
    public void OnResync()
    {
        Resync(_logger);
    }

    /// <inheritdoc/>
    public void OnStoreFailed(Exception exception)
    {
        // The store already reported the failure of its operation. The message of the exception can hold local paths.
        ArgumentNullException.ThrowIfNull(exception);
        StoreFailed(_logger, TypeName(exception.InnerException ?? exception));
    }

    /// <inheritdoc/>
    public void OnFault(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        Fault(_logger, TypeName(exception));
    }

    /// <inheritdoc/>
    public void OnRunFinished(HealthSyncStatus status, HealthRunCounts counts)
    {
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(counts);
        RunFinished(_logger, status.Export, status.Import, status.HistoryLimited, status.Pending, status.Failed, counts.Exported, counts.Deleted, counts.Imported, counts.Removed);
    }

    private static string TypeName(Exception exception)
    {
        return exception.GetType().FullName ?? exception.GetType().Name;
    }

    [LoggerMessage(EventId = 70, EventName = "HealthAccessChanged", Level = LogLevel.Information, Message = "Health Connect access changed: available={Available} granted={Granted}")]
    private static partial void AccessChanged(ILogger logger, bool available, HealthPermissions granted);

    [LoggerMessage(EventId = 71, EventName = "HealthSyncAttemptFailed", Level = LogLevel.Debug, Message = "A Health Connect {Operation} attempt failed: attempt={Attempt} failure={Failure} retryInSeconds={RetryInSeconds}")]
    private static partial void AttemptFailed(ILogger logger, HealthQueueOperation operation, int attempt, HealthFailure failure, long retryInSeconds);

    [LoggerMessage(EventId = 72, EventName = "HealthSyncRetrySucceeded", Level = LogLevel.Information, Message = "A Health Connect {Operation} succeeded after failedAttempts={FailedAttempts}")]
    private static partial void RetrySucceeded(ILogger logger, HealthQueueOperation operation, int failedAttempts);

    [LoggerMessage(EventId = 73, EventName = "HealthSyncTerminalFailure", Level = LogLevel.Error, Message = "Health Connect refused a {Operation}: attempts={Attempts} failure={Failure}. Only a correction or a manual retry tries it again.")]
    private static partial void TerminalFailure(ILogger logger, HealthQueueOperation operation, int attempts, HealthFailure failure);

    [LoggerMessage(EventId = 74, EventName = "HealthImportReadFailed", Level = LogLevel.Debug, Message = "A Health Connect import read failed: attempt={Attempt} failure={Failure} retryInSeconds={RetryInSeconds}")]
    private static partial void ImportFailed(ILogger logger, int attempt, HealthFailure failure, long retryInSeconds);

    [LoggerMessage(EventId = 75, EventName = "HealthImportResync", Level = LogLevel.Warning, Message = "The Health Connect change token expired. The import read the read window again, and older changes can be missing.")]
    private static partial void Resync(ILogger logger);

    [LoggerMessage(EventId = 76, EventName = "HealthSyncRunFinished", Level = LogLevel.Debug, Message = "Health Connect sync finished: export={Export} import={Import} historyLimited={HistoryLimited} pending={Pending} failed={Failed} exported={Exported} deleted={Deleted} imported={Imported} removed={Removed}")]
    private static partial void RunFinished(ILogger logger, HealthExportState export, HealthImportState import, bool historyLimited, int pending, int failed, int exported, int deleted, int imported, int removed);

    [LoggerMessage(EventId = 77, EventName = "HealthSyncStoreFailed", Level = LogLevel.Warning, Message = "The Health Connect sync stopped after a store failure and tries again at the next run: {ExceptionType}")]
    private static partial void StoreFailed(ILogger logger, string exceptionType);

    [LoggerMessage(EventId = 78, EventName = "HealthSyncFault", Level = LogLevel.Warning, Message = "The Health Connect sync had a fault and tries again at the next run: {ExceptionType}")]
    private static partial void Fault(ILogger logger, string exceptionType);
}
