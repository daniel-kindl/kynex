using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Core.Training;
using Kynex.Infrastructure.HealthSync;
using Kynex.Infrastructure.Tests.Storage;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.HealthSync;

/// <summary>
/// R-036 and the observability of #18: the sync log has the permission state, the retry outcomes, the terminal failure
/// categories, the resyncs and the run counts. It never has a record ID, a workout ID, a package, an app name or a value.
/// </summary>
public sealed class HealthSyncLogTests : IDisposable
{
    private const string MARKER_PACKAGE = "com.example.markerpackage";
    private const string MARKER_RECORD = "marker-record-7f3a";
    private const string MARKER_LABEL = "Marker App Label";

    private readonly CollectingLogger<HealthSyncLog> _logger = new();
    private readonly HealthSyncLog _log;
    private readonly HealthSyncTestStore _test = new();

    public HealthSyncLogTests()
    {
        _log = new HealthSyncLog(_logger);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _test.Dispose();
    }

    [Fact]
    public void AnAccessChangeIsInformationWithThePermissionState()
    {
        _log.OnAccessChanged(new HealthAccess(IsAvailable: true, HealthPermissions.ExerciseRead));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(70, entry.EventId.Id);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(["Available", "Granted"], entry.FieldNames);
        Assert.Contains("ExerciseRead", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFailedAttemptIsDebugWithItsCategoryAndWait()
    {
        _log.OnAttemptFailed(HealthQueueOperation.Delete, 2, HealthFailure.RateLimited, TimeSpan.FromSeconds(60));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(71, entry.EventId.Id);
        Assert.Equal(LogLevel.Debug, entry.Level);
        Assert.Equal(["Operation", "Attempt", "Failure", "RetryInSeconds"], entry.FieldNames);
        Assert.Contains("RateLimited", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARetryThatSucceededIsInformation()
    {
        _log.OnRetrySucceeded(HealthQueueOperation.Upsert, 3);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(72, entry.EventId.Id);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(["Operation", "FailedAttempts"], entry.FieldNames);
    }

    [Fact]
    public void ATerminalFailureIsAnErrorWithItsCategory()
    {
        _log.OnTerminalFailure(HealthQueueOperation.Upsert, 1, HealthFailure.Rejected);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(73, entry.EventId.Id);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal(["Operation", "Attempts", "Failure"], entry.FieldNames);
        Assert.Contains("Rejected", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFailedImportReadIsDebugAndAResyncIsAWarning()
    {
        _log.OnImportFailed(1, HealthFailure.Transient, TimeSpan.FromSeconds(30));
        _log.OnResync();

        Assert.Equal([74, 75], _logger.Entries.Select(static entry => entry.EventId.Id));
        Assert.Equal([LogLevel.Debug, LogLevel.Warning], _logger.Entries.Select(static entry => entry.Level));
        Assert.Equal(["Attempt", "Failure", "RetryInSeconds"], _logger.Entries[0].FieldNames);
        Assert.Empty(_logger.Entries[1].FieldNames);
    }

    [Fact]
    public void AFinishedRunIsDebugWithTheStateAndTheCounts()
    {
        HealthSyncStatus status = new(HealthExportState.Retrying, HealthPermissions.All, 2, 1, NextAttemptAt: null, HealthFailure.Transient, IsRunning: false);

        _log.OnRunFinished(status with { Import = HealthImportState.UpToDate, HistoryLimited = true }, new HealthRunCounts(3, 1, 4, 2));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(76, entry.EventId.Id);
        Assert.Equal(LogLevel.Debug, entry.Level);
        Assert.Equal(["Export", "Import", "HistoryLimited", "Pending", "Failed", "Exported", "Deleted", "Imported", "Removed"], entry.FieldNames);
    }

    [Fact]
    public void AStoreFailureAndAFaultHaveOnlyTheExceptionType()
    {
        _log.OnStoreFailed(new WorkoutStoreException("synthetic detail " + MARKER_RECORD, new InvalidOperationException("inner detail")));
        _log.OnFault(new InvalidOperationException("synthetic detail " + MARKER_RECORD));

        Assert.Equal([77, 78], _logger.Entries.Select(static entry => entry.EventId.Id));
        Assert.All(_logger.Entries, static entry =>
        {
            Assert.Equal(LogLevel.Warning, entry.Level);
            Assert.Null(entry.Exception);
            Assert.DoesNotContain("detail", entry.AllText, StringComparison.Ordinal);
            Assert.Equal(["ExceptionType"], entry.FieldNames);
        });
    }

    [Fact]
    public async Task ASyncRunLogsNoRecordIdWorkoutIdPackageOrAppName()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_test.Store, _test.Clock);
        FakeHealthPlatform platform = _test.Platform;
        platform.Write(FakeHealthPlatform.Session(MARKER_PACKAGE, MARKER_RECORD, HealthSyncTestStore.T0, TimeSpan.FromMinutes(30)) with { AppLabel = MARKER_LABEL });
        platform.UpsertFailures.Enqueue(HealthFailure.Transient);
        platform.UpsertFailures.Enqueue(HealthFailure.Rejected);
        using HealthConnectSync sync = new(platform, new SqliteHealthSyncStore(_test.Store.Open()), _test.Clock, _log);

        _ = await sync.RunAsync(force: false, Cancel);
        _ = await sync.RunAsync(force: true, Cancel);
        _ = await sync.RunAsync(force: true, Cancel);
        _ = platform.ExpiredTokens.Add(platform.CurrentToken);
        platform.Remove(MARKER_RECORD);
        _ = await sync.RunAsync(force: true, Cancel);

        Assert.Equal([70, 71, 72, 73, 75, 76], _logger.Entries.Select(static entry => entry.EventId.Id).Distinct().Order());
        string[] markers =
        [
            .. new[] { workouts.Morning, workouts.Evening }.SelectMany(static id => new[] { id.ToString("D"), id.ToString("N") }),
            MARKER_PACKAGE,
            MARKER_RECORD,
            MARKER_LABEL,
            "kynex-",
            FakeHealthPlatform.KYNEX,
        ];
        IEnumerable<string> texts = _logger.Entries.Select(static entry => entry.AllText);
        Assert.All(markers, marker => Assert.DoesNotContain(texts, text => text.Contains(marker, StringComparison.OrdinalIgnoreCase)));
    }
}
