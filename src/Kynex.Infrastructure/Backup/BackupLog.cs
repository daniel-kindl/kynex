using System;
using Kynex.Core.Backup;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// Writes the outcomes of the backup commands to the log: the export counts, the failure categories, the restore mode and
/// counts, and the outcome of the check at the launch. No event holds a file name, a path, a password, an identifier or
/// the content of a record.
/// </summary>
/// <param name="logger">The logger.</param>
public sealed partial class BackupLog(ILogger<BackupLog> logger) : IBackupListener
{
    private readonly ILogger<BackupLog> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc/>
    public void OnExported(BackupSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        BackupCounts counts = summary.Counts;
        Exported(_logger, summary.IsEncrypted, counts.Workouts, counts.HeartRateEntries, counts.Tombstones, counts.Routines, counts.CustomExercises);
    }

    /// <inheritdoc/>
    public void OnExportFailed(BackupFailure failure)
    {
        ExportFailed(_logger, failure);
    }

    /// <inheritdoc/>
    public void OnCheckFailed(BackupFailure failure)
    {
        CheckFailed(_logger, failure);
    }

    /// <inheritdoc/>
    public void OnRestored(RestoreMode mode, int written, int deleted)
    {
        Restored(_logger, mode, written, deleted);
    }

    /// <inheritdoc/>
    public void OnRestoreFailed(BackupFailure failure)
    {
        RestoreFailed(_logger, failure);
    }

    /// <inheritdoc/>
    public void OnRecovered(RestoreRecovery recovery)
    {
        Recovered(_logger, recovery);
    }

    /// <summary>Writes that the store came from another installation, so the check reset its Health Connect sync state.</summary>
    public void OnInstallationChanged()
    {
        InstallationChanged(_logger);
    }

    /// <summary>Writes that the installation check failed. The next launch checks again.</summary>
    /// <param name="exception">The failure. Only its type goes to the log, because its message can hold a path.</param>
    public void OnInstallationCheckFailed(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        InstallationCheckFailed(_logger, exception.GetType().FullName ?? exception.GetType().Name);
    }

    [LoggerMessage(EventId = 80, EventName = "BackupExported", Level = LogLevel.Information, Message = "A backup was written: encrypted={Encrypted} workouts={Workouts} heartRateEntries={HeartRateEntries} tombstones={Tombstones} routines={Routines} customExercises={CustomExercises}")]
    private static partial void Exported(ILogger logger, bool encrypted, int workouts, long heartRateEntries, int tombstones, int routines, int customExercises);

    [LoggerMessage(EventId = 81, EventName = "BackupExportFailed", Level = LogLevel.Warning, Message = "A backup could not be written: failure={Failure}")]
    private static partial void ExportFailed(ILogger logger, BackupFailure failure);

    [LoggerMessage(EventId = 82, EventName = "BackupCheckFailed", Level = LogLevel.Information, Message = "A picked backup file was refused: failure={Failure}")]
    private static partial void CheckFailed(ILogger logger, BackupFailure failure);

    [LoggerMessage(EventId = 83, EventName = "BackupRestored", Level = LogLevel.Information, Message = "A restore completed: mode={Mode} written={Written} deleted={Deleted}")]
    private static partial void Restored(ILogger logger, RestoreMode mode, int written, int deleted);

    [LoggerMessage(EventId = 84, EventName = "BackupRestoreFailed", Level = LogLevel.Warning, Message = "A restore failed and the local data did not change: failure={Failure}")]
    private static partial void RestoreFailed(ILogger logger, BackupFailure failure);

    [LoggerMessage(EventId = 85, EventName = "BackupRecovered", Level = LogLevel.Warning, Message = "The launch check found an interrupted restore: recovery={Recovery}")]
    private static partial void Recovered(ILogger logger, RestoreRecovery recovery);

    [LoggerMessage(EventId = 86, EventName = "BackupInstallationChanged", Level = LogLevel.Warning, Message = "The store came from another installation. Kynex reset the Health Connect sync state, and the next sync writes the workouts again.")]
    private static partial void InstallationChanged(ILogger logger);

    [LoggerMessage(EventId = 87, EventName = "BackupInstallationCheckFailed", Level = LogLevel.Warning, Message = "The installation check failed and runs again at the next launch: {ExceptionType}")]
    private static partial void InstallationCheckFailed(ILogger logger, string exceptionType);
}
