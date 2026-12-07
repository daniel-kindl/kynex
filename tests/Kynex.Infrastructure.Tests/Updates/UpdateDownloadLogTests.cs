using System;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>The download events have the release tag and categories, and no URL, entity tag or path.</summary>
public sealed class UpdateDownloadLogTests
{
    private readonly CollectingLogger<UpdateDownloadLog> _logger = new();
    private readonly UpdateDownloadLog _log;

    public UpdateDownloadLogTests()
    {
        _log = new UpdateDownloadLog(_logger);
    }

    [Fact]
    public void ARetryHasTheAttemptTheCategoryAndTheDelay()
    {
        _log.OnRetry(new DownloadRetry("v1.2.0", 2, RetryCategory.ServerError, TimeSpan.FromSeconds(4)));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(64, entry.EventId.Id);
        Assert.Equal(LogLevel.Debug, entry.Level);
        Assert.Equal(["Tag", "Attempt", "Category", "DelaySeconds"], entry.FieldNames);
    }

    [Fact]
    public void ARestartIsAWarning()
    {
        _log.OnRestart("v1.2.0", DownloadRestart.ValidatorChanged);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(65, entry.EventId.Id);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(["Tag", "Reason"], entry.FieldNames);
    }

    [Theory]
    [InlineData(DownloadOutcome.Ready, DownloadFailure.None, LogLevel.Information)]
    [InlineData(DownloadOutcome.Interrupted, DownloadFailure.None, LogLevel.Information)]
    [InlineData(DownloadOutcome.Failed, DownloadFailure.Offline, LogLevel.Warning)]
    [InlineData(DownloadOutcome.Failed, DownloadFailure.HashMismatch, LogLevel.Error)]
    [InlineData(DownloadOutcome.Failed, DownloadFailure.SizeMismatch, LogLevel.Error)]
    public void AResultHasItsLevel(DownloadOutcome outcome, DownloadFailure failure, LogLevel level)
    {
        _log.OnFinished("v1.2.0", new DownloadResult(outcome, failure, 300));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(66, entry.EventId.Id);
        Assert.Equal(level, entry.Level);
        Assert.Equal(["Tag", "Outcome", "Failure", "Bytes"], entry.FieldNames);
    }

    [Fact]
    public void ARefusalHasTheReason()
    {
        _log.OnRefused(tag: null, DownloadFailure.RevocationNotFresh);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(67, entry.EventId.Id);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("RevocationNotFresh", entry.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(InstallFailure.WorkoutOpen, LogLevel.Information)]
    [InlineData(InstallFailure.PermissionNeeded, LogLevel.Information)]
    [InlineData(InstallFailure.Cancelled, LogLevel.Information)]
    [InlineData(InstallFailure.RevocationNotFresh, LogLevel.Warning)]
    [InlineData(InstallFailure.LowStorage, LogLevel.Warning)]
    [InlineData(InstallFailure.SignerMismatch, LogLevel.Error)]
    [InlineData(InstallFailure.FileChanged, LogLevel.Error)]
    [InlineData(InstallFailure.InstallerFailed, LogLevel.Error)]
    public void AnInstallFailureHasTheReasonAndItsLevel(InstallFailure reason, LogLevel level)
    {
        _log.OnInstallFailed("v1.2.0", reason);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(90, entry.EventId.Id);
        Assert.Equal("UpdateInstallFailed", entry.EventId.Name);
        Assert.Equal(level, entry.Level);
        Assert.Equal(["Tag", "Reason"], entry.FieldNames);
        Assert.Contains(reason.ToString(), entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AHandoffHasTheTagOnly()
    {
        _log.OnInstallHandedOff("v1.2.0");

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(91, entry.EventId.Id);
        Assert.Equal("UpdateInstallHandedOff", entry.EventId.Name);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(["Tag"], entry.FieldNames);
    }

    [Fact]
    public void ACleanupHasTheReason()
    {
        _log.OnCleanedUp("v1.2.0", CleanupReason.Revoked);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(68, entry.EventId.Id);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(["Tag", "Reason"], entry.FieldNames);
    }

    [Theory]
    [InlineData(TransferRecovery.JobPending, LogLevel.Information)]
    [InlineData(TransferRecovery.Rescheduled, LogLevel.Information)]
    [InlineData(TransferRecovery.NotRescheduled, LogLevel.Warning)]
    [InlineData(TransferRecovery.StoppedByUser, LogLevel.Information)]
    public void ARecoveryHasItsResult(TransferRecovery recovery, LogLevel level)
    {
        _log.OnRecovered("v1.2.0", recovery);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(70, entry.EventId.Id);
        Assert.Equal(level, entry.Level);
        Assert.Equal(["Tag", "Recovery"], entry.FieldNames);
    }

    [Fact]
    public void AJobStartIsLogged()
    {
        _log.OnJobStarted();

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(71, entry.EventId.Id);
        Assert.Equal(LogLevel.Information, entry.Level);
    }

    [Fact]
    public void AJobStopHasTheStopReason()
    {
        _log.OnJobStopped("Timeout");

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(72, entry.EventId.Id);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(["StopReason"], entry.FieldNames);
        Assert.Contains("Timeout", entry.Message, StringComparison.Ordinal);
    }
}
