using System;
using Kynex.Core.Updates;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// The log events of the update check. An event has the release tag, the categories and the sequence numbers. It has no
/// URL, no response body, no ETag value, no path and no exception text.
/// </summary>
/// <param name="logger">The logger.</param>
public sealed partial class UpdateCheckLog(ILogger<UpdateCheckLog> logger) : IUpdateCheckListener
{
    private readonly ILogger _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc/>
    public void OnReleaseRejected(RejectedRelease release)
    {
        ArgumentNullException.ThrowIfNull(release);
        LogLevel level = release.Rejection switch
        {
            ReleaseRejection.NotStable or ReleaseRejection.InvalidTag or ReleaseRejection.Incomplete
                or ReleaseRejection.AssetNotUploaded or ReleaseRejection.NotNewer => LogLevel.Debug,
            ReleaseRejection.Revoked or ReleaseRejection.Incompatible => LogLevel.Information,
            ReleaseRejection.ForeignRepository or ReleaseRejection.ForeignAsset or ReleaseRejection.AssetMismatch
                or ReleaseRejection.Oversized or ReleaseRejection.InvalidSignature or ReleaseRejection.NotCanonical
                or ReleaseRejection.UnknownSchema or ReleaseRejection.Malformed or ReleaseRejection.ConflictingMetadata
                or ReleaseRejection.ForeignApplication or ReleaseRejection.ForeignCertificate or ReleaseRejection.Replayed => LogLevel.Warning,
            _ => LogLevel.Warning,
        };
        ReleaseRejected(_logger, level, release.Tag, release.Rejection);
    }

    /// <inheritdoc/>
    public void OnLedgerObserved(LedgerObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        LogLevel level = observation.Outcome switch
        {
            LedgerOutcome.Accepted => LogLevel.Information,
            LedgerOutcome.Unchanged => LogLevel.Debug,
            LedgerOutcome.Replayed or LedgerOutcome.Conflicting or LedgerOutcome.Invalid => LogLevel.Warning,
            _ => LogLevel.Warning,
        };
        LedgerObserved(_logger, level, observation.Source, observation.Outcome, observation.Sequence, observation.Rejection);
    }

    /// <inheritdoc/>
    public void OnStoreFailed(string operation, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        StoreFailed(_logger, operation, (exception.InnerException ?? exception).GetType().Name);
    }

    /// <inheritdoc/>
    public void OnCheckFinished(UpdateCheckTrigger trigger, UpdateStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        CheckFinished(_logger, trigger, status.Outcome, status.Failure, status.Revocation, status.Candidate is not null, status.InstalledRevoked, status.IsCached);
    }

    [LoggerMessage(EventId = 60, EventName = "UpdateReleaseRejected", Message = "Release {Tag} rejected: {Rejection}")]
    private static partial void ReleaseRejected(ILogger logger, LogLevel level, string tag, ReleaseRejection rejection);

    [LoggerMessage(EventId = 61, EventName = "UpdateLedgerObserved", Message = "Revocation ledger from {Source}: {Outcome}, sequence {Sequence}, rejection {Rejection}")]
    private static partial void LedgerObserved(ILogger logger, LogLevel level, LedgerSource source, LedgerOutcome outcome, long? sequence, ReleaseRejection? rejection);

    [LoggerMessage(EventId = 62, EventName = "UpdateStateFailed", Level = LogLevel.Error, Message = "Update state {Operation} failed: {ExceptionType}")]
    private static partial void StoreFailed(ILogger logger, string operation, string exceptionType);

    [LoggerMessage(
        EventId = 63,
        EventName = "UpdateCheckFinished",
        Level = LogLevel.Information,
        Message = "Update check {Trigger} finished: {Outcome}, failure {Failure}, revocation {Revocation}, candidate {HasCandidate}, installed revoked {InstalledRevoked}, cached {IsCached}")]
    private static partial void CheckFinished(
        ILogger logger,
        UpdateCheckTrigger trigger,
        UpdateCheckOutcome outcome,
        RetryCategory failure,
        RevocationState revocation,
        bool hasCandidate,
        bool installedRevoked,
        bool isCached);
}
