using System;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Recording;

/// <summary>
/// Writes the diagnostics of the recording service (REC-001 step 1): the service state, the receive counts and the
/// monotonic time of each event. A REC-001 run compares them with the trace of the transmitter. No event holds a heart
/// rate value, a sensor address, a sensor name or a payload (C-004, R-036).
/// </summary>
/// <param name="logger">The logger.</param>
public sealed partial class RecordingLog(ILogger<RecordingLog> logger)
{
    private readonly ILogger<RecordingLog> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>
    /// Reports that the process started (REC-001 step 1). A REC-001 run uses it to see that Android ended the process
    /// and started it again.
    /// </summary>
    /// <param name="elapsed">The monotonic time since boot.</param>
    public void OnProcessStarted(TimeSpan elapsed)
    {
        ProcessStarted(_logger, (long)elapsed.TotalMilliseconds);
    }

    /// <summary>
    /// Reports that Android refused to start the service in the foreground. The workout goes on in the app, but it does
    /// not record with the screen off, so it is a warning.
    /// </summary>
    /// <param name="exceptionType">The type of the exception from Android. The message is not logged.</param>
    /// <param name="elapsed">The monotonic time since boot.</param>
    public void OnServiceNotStarted(Type exceptionType, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(exceptionType);
        NotStarted(_logger, exceptionType.FullName, (long)elapsed.TotalMilliseconds);
    }

    /// <summary>Reports that the service started in the foreground.</summary>
    /// <param name="state">The state of the open session.</param>
    /// <param name="elapsed">The monotonic time since boot.</param>
    public void OnServiceStarted(WorkoutSessionState state, TimeSpan elapsed)
    {
        Started(_logger, state, (long)elapsed.TotalMilliseconds);
    }

    /// <summary>Reports that the open session changed its state, for example a pause.</summary>
    /// <param name="state">The new state.</param>
    /// <param name="elapsed">The monotonic time since boot.</param>
    public void OnServiceStateChanged(WorkoutSessionState state, TimeSpan elapsed)
    {
        StateChanged(_logger, state, (long)elapsed.TotalMilliseconds);
    }

    /// <summary>
    /// Reports that the service stopped. A stop that the end of the session did not ask for is unexpected: it can end the
    /// recording, so it is a warning.
    /// </summary>
    /// <param name="expected">True when the session ended.</param>
    /// <param name="elapsed">The monotonic time since boot.</param>
    public void OnServiceStopped(bool expected, TimeSpan elapsed)
    {
        LogLevel level = expected ? LogLevel.Information : LogLevel.Warning;
        Stopped(_logger, level, expected, (long)elapsed.TotalMilliseconds);
    }

    /// <summary>Reports the counts of the recording so far. The service calls it once a minute.</summary>
    /// <param name="counts">The counts.</param>
    /// <param name="elapsed">The monotonic time since boot.</param>
    public void OnReceiveCounts(HeartRateCounts counts, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(counts);
        ReceiveCounts(_logger, counts.Valid, counts.Invalid, counts.Stored, counts.ConnectAttempts, (long)elapsed.TotalMilliseconds);
    }

    [LoggerMessage(EventId = 30, EventName = "RecordingServiceStarted", Level = LogLevel.Information, Message = "The recording service started: state={State} elapsedMilliseconds={ElapsedMilliseconds}")]
    private static partial void Started(ILogger logger, WorkoutSessionState state, long elapsedMilliseconds);

    [LoggerMessage(EventId = 31, EventName = "RecordingServiceStateChanged", Level = LogLevel.Information, Message = "The recorded session changed: state={State} elapsedMilliseconds={ElapsedMilliseconds}")]
    private static partial void StateChanged(ILogger logger, WorkoutSessionState state, long elapsedMilliseconds);

    [LoggerMessage(EventId = 32, EventName = "RecordingServiceStopped", Message = "The recording service stopped: expected={Expected} elapsedMilliseconds={ElapsedMilliseconds}")]
    private static partial void Stopped(ILogger logger, LogLevel level, bool expected, long elapsedMilliseconds);

    [LoggerMessage(EventId = 33, EventName = "RecordingReceiveCounts", Level = LogLevel.Information, Message = "Recording counts: valid={Valid} invalid={Invalid} stored={Stored} connectAttempts={ConnectAttempts} elapsedMilliseconds={ElapsedMilliseconds}")]
    private static partial void ReceiveCounts(ILogger logger, int valid, int invalid, int stored, int connectAttempts, long elapsedMilliseconds);

    [LoggerMessage(EventId = 34, EventName = "RecordingProcessStarted", Level = LogLevel.Information, Message = "The process started: elapsedMilliseconds={ElapsedMilliseconds}")]
    private static partial void ProcessStarted(ILogger logger, long elapsedMilliseconds);

    [LoggerMessage(EventId = 35, EventName = "RecordingServiceNotStarted", Level = LogLevel.Warning, Message = "Android refused the recording service: exceptionType={ExceptionType} elapsedMilliseconds={ElapsedMilliseconds}")]
    private static partial void NotStarted(ILogger logger, string? exceptionType, long elapsedMilliseconds);
}
