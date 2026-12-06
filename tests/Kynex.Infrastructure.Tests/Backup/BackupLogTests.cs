using System;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Backup;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>
/// The observability of #19: the backup log has the export counts, the failure categories, the restore mode and counts,
/// and the launch check outcome. It never has a file name, a path, a password, an identifier or the content of a record.
/// </summary>
public sealed class BackupLogTests
{
    private readonly CollectingLogger<BackupLog> _logger = new();
    private readonly BackupLog _log;

    public BackupLogTests()
    {
        _log = new BackupLog(_logger);
    }

    [Fact]
    public void AnExportIsInformationWithItsCounts()
    {
        _log.OnExported(new BackupSummary(BackupFiles.Now, 1, 20, new BackupCounts(2, 8, 1, 1, 2, 1), IsEncrypted: true));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(80, entry.EventId.Id);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(["Encrypted", "Workouts", "HeartRateEntries", "Tombstones", "Routines", "CustomExercises"], entry.FieldNames);
    }

    [Theory]
    [InlineData(81, BackupFailure.StorageFull)]
    [InlineData(82, BackupFailure.WrongPassword)]
    [InlineData(84, BackupFailure.Changed)]
    public void AFailureHasOnlyItsCategory(int eventId, BackupFailure failure)
    {
        Action<BackupFailure> log = eventId switch
        {
            81 => _log.OnExportFailed,
            82 => _log.OnCheckFailed,
            _ => _log.OnRestoreFailed,
        };

        log(failure);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(eventId, entry.EventId.Id);
        Assert.Equal(["Failure"], entry.FieldNames);
        Assert.Contains(failure.ToString(), entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARestoreIsInformationWithItsModeAndCounts()
    {
        _log.OnRestored(RestoreMode.Merge, 3, 1);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(83, entry.EventId.Id);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(["Mode", "Written", "Deleted"], entry.FieldNames);
    }

    [Fact]
    public void AnInterruptedRestoreIsAWarning()
    {
        _log.OnRecovered(RestoreRecovery.RolledBack);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(85, entry.EventId.Id);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("RolledBack", entry.Message, StringComparison.Ordinal);
    }
}
