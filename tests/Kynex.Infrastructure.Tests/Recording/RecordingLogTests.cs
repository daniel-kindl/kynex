using System;
using System.Linq;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Kynex.Infrastructure.Recording;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.Recording;

/// <summary>
/// REC-001 step 1: the recorder logs the service state, the receive counts and monotonic times, for controlled
/// diagnostics. No event holds a heart rate value or a sensor identity.
/// </summary>
public sealed class RecordingLogTests
{
    private readonly CollectingLogger<RecordingLog> _logger = new();

    [Fact]
    public void TheServiceStateIsInformationWithTheStateAndTheMonotonicTime()
    {
        RecordingLog log = new(_logger);

        log.OnServiceStarted(WorkoutSessionState.Active, TimeSpan.FromMilliseconds(12_345));
        log.OnServiceStateChanged(WorkoutSessionState.Paused, TimeSpan.FromMilliseconds(20_000));

        Assert.Equal(["RecordingServiceStarted", "RecordingServiceStateChanged"], _logger.Entries.Select(static entry => entry.EventId.Name), StringComparer.Ordinal);
        Assert.All(_logger.Entries, static entry => Assert.Equal(LogLevel.Information, entry.Level));
        Assert.Equal(WorkoutSessionState.Active, Field(_logger.Entries[0], "State"));
        Assert.Equal(12_345L, Field(_logger.Entries[0], "ElapsedMilliseconds"));
        Assert.Equal(WorkoutSessionState.Paused, Field(_logger.Entries[1], "State"));
    }

    [Fact]
    public void AStopAtTheEndOfTheSessionIsInformationAndAnUnexpectedStopIsAWarning()
    {
        RecordingLog log = new(_logger);

        log.OnServiceStopped(expected: true, TimeSpan.FromSeconds(60));
        log.OnServiceStopped(expected: false, TimeSpan.FromSeconds(61));

        Assert.Equal([LogLevel.Information, LogLevel.Warning], _logger.Entries.Select(static entry => entry.Level));
        Assert.All(_logger.Entries, static entry => Assert.Equal("RecordingServiceStopped", entry.EventId.Name));
        Assert.Equal(true, Field(_logger.Entries[0], "Expected"));
        Assert.Equal(61_000L, Field(_logger.Entries[1], "ElapsedMilliseconds"));
    }

    [Fact]
    public void TheReceiveCountsHaveTheCountsAndTheMonotonicTimeAndNoValue()
    {
        RecordingLog log = new(_logger);

        log.OnReceiveCounts(new HeartRateCounts(Valid: 187, Invalid: 1, Stored: 186, ConnectAttempts: 2), TimeSpan.FromMinutes(3));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal("RecordingReceiveCounts", entry.EventId.Name);
        Assert.Equal(["Valid", "Invalid", "Stored", "ConnectAttempts", "ElapsedMilliseconds"], entry.FieldNames, StringComparer.Ordinal);
        Assert.Equal(187, Field(entry, "Valid"));
        Assert.Equal(180_000L, Field(entry, "ElapsedMilliseconds"));
    }

    [Fact]
    public void AProcessStartIsInformationWithTheMonotonicTime()
    {
        RecordingLog log = new(_logger);

        log.OnProcessStarted(TimeSpan.FromMilliseconds(4_321));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal("RecordingProcessStarted", entry.EventId.Name);
        Assert.Equal(["ElapsedMilliseconds"], entry.FieldNames, StringComparer.Ordinal);
        Assert.Equal(4_321L, Field(entry, "ElapsedMilliseconds"));
    }

    [Fact]
    public void ARefusedStartIsOneWarningWithTheExceptionTypeAndTheMonotonicTime()
    {
        RecordingLog log = new(_logger);

        log.OnServiceNotStarted(typeof(InvalidOperationException), TimeSpan.FromSeconds(5));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("RecordingServiceNotStarted", entry.EventId.Name);
        Assert.Equal("System.InvalidOperationException", Field(entry, "ExceptionType"));
        Assert.Equal(5_000L, Field(entry, "ElapsedMilliseconds"));
    }

    private static object? Field(LogEntry entry, string name)
    {
        return entry.Fields.Single(field => string.Equals(field.Key, name, StringComparison.Ordinal)).Value;
    }
}
