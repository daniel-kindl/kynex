using System;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

public sealed class UpdateCheckLogTests
{
    private readonly CollectingLogger<UpdateCheckLog> _logger = new();
    private readonly UpdateCheckLog _log;

    public UpdateCheckLogTests()
    {
        _log = new UpdateCheckLog(_logger);
    }

    [Fact]
    public void AnIgnoredReleaseIsDebugAndARejectedSignatureIsAWarning()
    {
        _log.OnReleaseRejected(new RejectedRelease("v2.0.0", ReleaseRejection.NotStable));
        _log.OnReleaseRejected(new RejectedRelease("v1.3.0", ReleaseRejection.InvalidSignature));

        LogEntry ignored = _logger.Entries[0];
        LogEntry rejected = _logger.Entries[1];
        Assert.Equal(60, ignored.EventId.Id);
        Assert.Equal(LogLevel.Debug, ignored.Level);
        Assert.Equal(["Tag", "Rejection"], ignored.FieldNames);
        Assert.Equal(LogLevel.Warning, rejected.Level);
        Assert.Contains("InvalidSignature", rejected.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(LedgerOutcome.Accepted, LogLevel.Information)]
    [InlineData(LedgerOutcome.Unchanged, LogLevel.Debug)]
    [InlineData(LedgerOutcome.Replayed, LogLevel.Warning)]
    [InlineData(LedgerOutcome.Conflicting, LogLevel.Warning)]
    [InlineData(LedgerOutcome.Invalid, LogLevel.Warning)]
    public void ALedgerObservationHasItsLevel(LedgerOutcome outcome, LogLevel level)
    {
        _log.OnLedgerObserved(new LedgerObservation(LedgerSource.Live, outcome, 3, Rejection: null));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(61, entry.EventId.Id);
        Assert.Equal(level, entry.Level);
        Assert.Equal(["Source", "Outcome", "Sequence", "Rejection"], entry.FieldNames);
    }

    [Fact]
    public void AStoreFailureHasNoExceptionText()
    {
        _log.OnStoreFailed("save", new UpdateStateException("synthetic detail /data/user/0/path", new InvalidOperationException("inner detail")));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(62, entry.EventId.Id);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Null(entry.Exception);
        Assert.DoesNotContain("detail", entry.AllText, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException", entry.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public void AFinishedCheckHasItsOutcome()
    {
        _log.OnCheckFinished(UpdateCheckTrigger.Manual, new UpdateStatus { Outcome = UpdateCheckOutcome.Failed, Failure = RetryCategory.RateLimited, Revocation = RevocationState.CachedOnly, IsCached = true });

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(63, entry.EventId.Id);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(["Trigger", "Outcome", "Failure", "Revocation", "HasCandidate", "InstalledRevoked", "IsCached"], entry.FieldNames);
        Assert.Contains("RateLimited", entry.Message, StringComparison.Ordinal);
    }
}
