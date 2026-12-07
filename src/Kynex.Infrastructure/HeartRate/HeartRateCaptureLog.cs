using System;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.HeartRate;

/// <summary>
/// Writes the outcomes of the heart rate capture to the log: connection outcomes, state changes and aggregate counts.
/// No event holds a heart rate value, a sensor address, a sensor name or a payload (C-004, R-036).
/// </summary>
/// <param name="logger">The logger.</param>
public sealed partial class HeartRateCaptureLog(ILogger<HeartRateCaptureLog> logger) : IHeartRateCaptureListener
{
    private readonly ILogger<HeartRateCaptureLog> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc/>
    public void OnStatusChanged(HeartRateStatus previous, HeartRateStatus current)
    {
        StatusChanged(_logger, previous, current);
    }

    /// <inheritdoc/>
    public void OnConnectAttempt(HeartRateConnectOutcome outcome)
    {
        // A failed attempt is a retry: the capture tries again 5 s later. The status change reports the outage once.
        ConnectAttempt(_logger, outcome == HeartRateConnectOutcome.Connected ? LogLevel.Information : LogLevel.Debug, outcome);
    }

    /// <inheritdoc/>
    public void OnReconnectAttempt(TimeSpan delay)
    {
        ReconnectAttempt(_logger, delay.TotalMilliseconds);
    }

    /// <inheritdoc/>
    public void OnStopped(HeartRateCounts counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        Stopped(_logger, counts.Valid, counts.Invalid, counts.Stored, counts.ConnectAttempts);
    }

    /// <inheritdoc/>
    public void OnInterrupted(TimeSpan? outage)
    {
        // A designed recovery with a degraded result: the ledger has a gap that Kynex does not fill.
        Interrupted(_logger, outage is { } time ? (long)time.TotalMilliseconds : null);
    }

    /// <inheritdoc/>
    public void OnStoreFailed(WorkoutStoreException exception)
    {
        SampleNotStored(_logger, exception);
    }

    /// <inheritdoc/>
    public void OnFault(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        Fault(_logger, exception.GetType().FullName ?? exception.GetType().Name);
    }

    [LoggerMessage(EventId = 20, EventName = "HeartRateStatusChanged", Level = LogLevel.Information, Message = "Heart rate status changed from {Previous} to {Current}")]
    private static partial void StatusChanged(ILogger logger, HeartRateStatus previous, HeartRateStatus current);

    [LoggerMessage(EventId = 21, EventName = "HeartRateConnectAttempt", Message = "Heart rate connect attempt: {Outcome}")]
    private static partial void ConnectAttempt(ILogger logger, LogLevel level, HeartRateConnectOutcome outcome);

    [LoggerMessage(EventId = 28, EventName = "HeartRateReconnectAttempt", Level = LogLevel.Information, Message = "Heart rate reconnect attempt issued: delayMilliseconds={DelayMilliseconds}")]
    private static partial void ReconnectAttempt(ILogger logger, double delayMilliseconds);

    [LoggerMessage(EventId = 22, EventName = "HeartRateCaptureStopped", Level = LogLevel.Information, Message = "Heart rate capture stopped: valid={Valid} invalid={Invalid} stored={Stored} connectAttempts={ConnectAttempts}")]
    private static partial void Stopped(ILogger logger, int valid, int invalid, int stored, int connectAttempts);

    [LoggerMessage(EventId = 27, EventName = "HeartRateRecordingInterrupted", Level = LogLevel.Warning, Message = "The heart rate recording ended with no stop: outageMilliseconds={OutageMilliseconds}")]
    private static partial void Interrupted(ILogger logger, long? outageMilliseconds);

    [LoggerMessage(EventId = 23, EventName = "HeartRateSampleNotStored", Level = LogLevel.Warning, Message = "A heart rate entry was not stored. The capture goes on.")]
    private static partial void SampleNotStored(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 24, EventName = "HeartRateCaptureFault", Level = LogLevel.Warning, Message = "The heart rate capture had a fault and goes on: {ExceptionType}")]
    private static partial void Fault(ILogger logger, string exceptionType);
}
