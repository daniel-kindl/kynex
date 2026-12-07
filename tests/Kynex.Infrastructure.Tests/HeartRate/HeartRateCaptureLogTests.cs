using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Kynex.Infrastructure.HeartRate;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.HeartRate;

/// <summary>
/// The log of the heart rate capture: connection outcomes, state changes and aggregate counts. No event holds a heart
/// rate value, a sensor address, a sensor name or a payload (C-004, R-036).
/// </summary>
public sealed class HeartRateCaptureLogTests
{
    private const string MARKER_ADDRESS = "C0:FF:EE:C0:FF:EE";
    private const string MARKER_NAME = "MarkerStrap4711";
    private const int MARKER_BPM = 187;

    private readonly CollectingLogger<HeartRateCaptureLog> _logger = new();

    [Fact]
    public void AStatusChangeIsAnInformationEventWithBothStatuses()
    {
        new HeartRateCaptureLog(_logger).OnStatusChanged(HeartRateStatus.Live, HeartRateStatus.Reconnecting);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal("HeartRateStatusChanged", entry.EventId.Name);
        Assert.Equal(HeartRateStatus.Live, Field(entry, "Previous"));
        Assert.Equal(HeartRateStatus.Reconnecting, Field(entry, "Current"));
    }

    [Fact]
    public void AConnectedAttemptIsInformationAndAFailedAttemptIsARetryAtDebug()
    {
        HeartRateCaptureLog log = new(_logger);

        log.OnConnectAttempt(HeartRateConnectOutcome.Connected);
        log.OnConnectAttempt(HeartRateConnectOutcome.Failed);

        Assert.Equal([LogLevel.Information, LogLevel.Debug], _logger.Entries.Select(static entry => entry.Level));
        Assert.All(_logger.Entries, static entry => Assert.Equal("HeartRateConnectAttempt", entry.EventId.Name));
        Assert.Equal(HeartRateConnectOutcome.Failed, Field(_logger.Entries[1], "Outcome"));
    }

    [Fact]
    public void AReconnectAttemptReportsItsDelayInMilliseconds()
    {
        new HeartRateCaptureLog(_logger).OnReconnectAttempt(TimeSpan.FromMilliseconds(42.6));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal("HeartRateReconnectAttempt", entry.EventId.Name);
        Assert.Equal(42.6, Field(entry, "DelayMilliseconds"));
    }

    [Fact]
    public void TheStopReportsTheCounts()
    {
        new HeartRateCaptureLog(_logger).OnStopped(new HeartRateCounts(Valid: 3600, Invalid: 2, Stored: 3599, ConnectAttempts: 4));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal("HeartRateCaptureStopped", entry.EventId.Name);
        Assert.Equal(3600, Field(entry, "Valid"));
        Assert.Equal(2, Field(entry, "Invalid"));
        Assert.Equal(3599, Field(entry, "Stored"));
        Assert.Equal(4, Field(entry, "ConnectAttempts"));
    }

    [Fact]
    public void AnInterruptionIsAWarningWithTheOutageInMilliseconds()
    {
        HeartRateCaptureLog log = new(_logger);

        log.OnInterrupted(TimeSpan.FromSeconds(42.5));
        log.OnInterrupted(outage: null);

        Assert.Equal([LogLevel.Warning, LogLevel.Warning], _logger.Entries.Select(static entry => entry.Level));
        Assert.All(_logger.Entries, static entry => Assert.Equal("HeartRateRecordingInterrupted", entry.EventId.Name));

        // REC-001 classifies events by ID. 25 and 26 belong to the Bluetooth scan events.
        Assert.All(_logger.Entries, static entry => Assert.Equal(27, entry.EventId.Id));
        Assert.Equal(42_500L, Field(_logger.Entries[0], "OutageMilliseconds"));
        Assert.Null(Field(_logger.Entries[1], "OutageMilliseconds"));
    }

    [Fact]
    public void AStoreFailureIsAWarningWithTheExceptionTypeAndTheCaptureGoesOn()
    {
        WorkoutStoreException failure = new("append-heart-rate failed");

        new HeartRateCaptureLog(_logger).OnStoreFailed(failure);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("HeartRateSampleNotStored", entry.EventId.Name);
        Assert.Same(failure, entry.Exception);
    }

    [Fact]
    public void AFaultIsAWarningWithTheExceptionTypeAndNotTheMessage()
    {
        InvalidOperationException fault = new($"GATT close failed for {MARKER_ADDRESS} {MARKER_NAME}");

        new HeartRateCaptureLog(_logger).OnFault(fault);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("HeartRateCaptureFault", entry.EventId.Name);
        Assert.Equal("System.InvalidOperationException", Field(entry, "ExceptionType"));
        Assert.Null(entry.Exception);
        Assert.DoesNotContain(MARKER_ADDRESS, entry.AllText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(MARKER_NAME, entry.AllText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ACaptureWithMarkerValuesLogsNoValueNoAddressAndNoName()
    {
        ManualTimeProvider clock = new(new DateTimeOffset(2026, 12, 5, 18, 0, 0, TimeSpan.Zero));
        HeartRateSensor marker = new(MARKER_ADDRESS, MARKER_NAME);
        ScriptedHeartRateSource source = new();
        MarkerStore store = new(marker);
        HeartRateCapture capture = new(source, store, clock, new HeartRateCaptureLog(_logger));
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable disposeCapture = capture.ConfigureAwait(false);

        await capture.StartAsync(Guid.NewGuid(), Cancel);
        await capture.WhenIdleAsync(Cancel);
        source.Current.OnMeasurement([0x06, MARKER_BPM]);
        source.Current.OnDisconnected();
        await capture.WhenIdleAsync(Cancel);
        await capture.StopAsync(Cancel);

        Assert.Contains(_logger.Entries, static entry => string.Equals(entry.EventId.Name, "HeartRateRecordingInterrupted", StringComparison.Ordinal));
        foreach (LogEntry entry in _logger.Entries)
        {
            string text = entry.AllText;
            Assert.DoesNotContain(MARKER_ADDRESS, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(MARKER_NAME, text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("187", text, StringComparison.Ordinal);
        }
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static object? Field(LogEntry entry, string name)
    {
        return entry.Fields.Single(field => string.Equals(field.Key, name, StringComparison.Ordinal)).Value;
    }

    /// <summary>
    /// A store that has the marker sensor as the preferred sensor and keeps nothing. Its ledger ends with a marker
    /// sample, so the start reports an interruption too.
    /// </summary>
    /// <param name="preferred">The preferred sensor.</param>
    private sealed class MarkerStore(HeartRateSensor preferred) : IHeartRateStore
    {
        public Task AppendAsync(Guid sessionId, HeartRateEntry entry, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task<System.Collections.Generic.IReadOnlyList<HeartRateEntry>> ReadAsync(Guid sessionId, CancellationToken cancellationToken)
        {
            return Task.FromResult<System.Collections.Generic.IReadOnlyList<HeartRateEntry>>([]);
        }

        public Task<HeartRateEntry?> FindLastAsync(Guid sessionId, CancellationToken cancellationToken)
        {
            HeartRateReceipt receipt = new(DateTimeOffset.UnixEpoch, TimeSpan.Zero);
            return Task.FromResult<HeartRateEntry?>(HeartRateEntry.Sample(preferred, MARKER_BPM, SensorContact.Detected, receipt));
        }

        public Task<HeartRateSensor?> FindPreferredAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<HeartRateSensor?>(preferred);
        }

        public Task SavePreferredAsync(HeartRateSensor sensor, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task ForgetPreferredAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
