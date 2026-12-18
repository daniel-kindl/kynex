using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Recording;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Kynex.Infrastructure.Tests.HeartRate;
using Xunit;

namespace Kynex.Infrastructure.Tests.Recording;

/// <summary>
/// R16: the recording follows the open session. The UI and the Android service share it, so the heart rate
/// capture and the notification start, change and end with the session, from either surface.
/// </summary>
public sealed class WorkoutRecordingTests : IAsyncDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly FakeNotificationController _notifications = new();
    private readonly FakeScreenWake _screen = new();
    private readonly ScriptedHeartRateSource _source = new();
    private readonly SqliteWorkoutStore _store;
    private readonly HeartRateCapture _capture;
    private readonly WorkoutSessionCommands _sessions;
    private readonly WorkoutRecording _recording;

    public WorkoutRecordingTests()
    {
        _store = SqliteWorkoutStore.Open(_database.Path, _logger);
        _capture = new HeartRateCapture(_source, new HeartRateStore(_store), _clock, new SilentCaptureListener());
        _sessions = new WorkoutSessionCommands(_store, _clock);
        _recording = new WorkoutRecording(_sessions, _capture, _notifications, _screen);
    }

    public async ValueTask DisposeAsync()
    {
        // A session change queues a sync that reads the store after the command returns. It must end before the folder goes.
        await _recording.WhenIdleAsync(CancellationToken.None).ConfigureAwait(false);
        _recording.Dispose();
        await _capture.DisposeAsync().ConfigureAwait(false);
        _database.Dispose();
    }

    [Fact]
    public async Task AStartedWorkoutStartsTheCaptureAndShowsTheNotification()
    {
        await new HeartRateStore(_store).SavePreferredAsync(s_strap, Cancel);

        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);
        await _capture.WhenIdleAsync(Cancel);

        Assert.Equal(sessionId, _recording.SessionId);
        Assert.Equal(HeartRateStatus.Connected, _capture.State.Status);
        Assert.Equal([WorkoutSessionState.Active], _notifications.Shown);
    }

    [Fact]
    public async Task APauseAndAResumeChangeTheNotificationAndKeepTheCapture()
    {
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;

        await _recording.WhenIdleAsync(Cancel);
        _ = await _sessions.PauseAsync(sessionId, Cancel);
        await _recording.WhenIdleAsync(Cancel);
        _ = await _sessions.ResumeAsync(sessionId, Cancel);
        await _recording.WhenIdleAsync(Cancel);

        Assert.Equal([WorkoutSessionState.Active, WorkoutSessionState.Paused, WorkoutSessionState.Active], _notifications.Shown);
        Assert.Equal(sessionId, _recording.SessionId);
        Assert.Equal(HeartRateStatus.NoSensor, _capture.State.Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FinishAndDiscardStopTheCaptureBeforeTheSessionEndsAndHideTheNotification(bool finish)
    {
        await new HeartRateStore(_store).SavePreferredAsync(s_strap, Cancel);
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);
        _clock.Advance(TimeSpan.FromSeconds(1));
        _source.Current.OnMeasurement([0x06, 120]);
        await _capture.WhenIdleAsync(Cancel);

        SessionCommandResult result = finish
            ? await _recording.FinishAsync(sessionId, Cancel)
            : await _recording.DiscardAsync(sessionId, Cancel);
        await _recording.WhenIdleAsync(Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(finish ? WorkoutSessionState.Completed : WorkoutSessionState.Discarded, result.Session!.State);
        Assert.Equal(HeartRateEntryKind.Stopped, (await new HeartRateStore(_store).ReadAsync(sessionId, Cancel))[^1].Kind);
        Assert.Null(_recording.SessionId);
        Assert.Equal(HeartRateStatus.Idle, _capture.State.Status);
        Assert.Null(_notifications.Shown[^1]);
    }

    [Fact]
    public async Task AFinishThatTheSessionRefusesRecordsAgain()
    {
        await new HeartRateStore(_store).SavePreferredAsync(s_strap, Cancel);
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);

        SessionCommandResult result = await _recording.FinishAsync(Guid.NewGuid(), Cancel);
        await _recording.WhenIdleAsync(Cancel);
        await _capture.WhenIdleAsync(Cancel);

        Assert.Equal(SessionCommandOutcome.NotFound, result.Outcome);
        Assert.Equal(sessionId, _recording.SessionId);
        Assert.Equal(HeartRateStatus.Connected, _capture.State.Status);
        Assert.Equal(WorkoutSessionState.Active, _notifications.Shown[^1]);
    }

    [Fact]
    public async Task ASyncAfterAProcessDeathRecordsTheOpenSessionAgainWithTheInterruption()
    {
        await new HeartRateStore(_store).SavePreferredAsync(s_strap, Cancel);
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);
        _clock.Advance(TimeSpan.FromSeconds(1));
        _source.Current.OnMeasurement([0x06, 120]);
        await _capture.WhenIdleAsync(Cancel);

        // A new process: a new store, a new capture and a new recording on the same file. Nothing stopped the first.
        _clock.Advance(TimeSpan.FromMinutes(5));
        SqliteWorkoutStore reopened = SqliteWorkoutStore.Open(_database.Path, _logger);
        FakeNotificationController notifications = new();
        HeartRateCapture capture = new(new ScriptedHeartRateSource(), new HeartRateStore(reopened), _clock, new SilentCaptureListener());
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable disposeCapture = capture.ConfigureAwait(false);
        using WorkoutRecording recording = new(new WorkoutSessionCommands(reopened, _clock), capture, notifications, new FakeScreenWake());

        await recording.SyncAsync(Cancel);

        Assert.Equal(sessionId, recording.SessionId);
        Assert.Equal([WorkoutSessionState.Active], notifications.Shown);
        HeartRateEntry[] ledger = [.. await new HeartRateStore(reopened).ReadAsync(sessionId, Cancel)];
        Assert.Equal(120, ledger.Single(static entry => entry.Kind == HeartRateEntryKind.Sample).BeatsPerMinute);
        Assert.Equal(HeartRateEntryKind.Interrupted, ledger.First(static entry => entry.Receipt.Utc > T0.AddSeconds(1)).Kind);
    }

    [Fact]
    public async Task APauseAndAResumeFromTheNotificationChangeTheRecordedSession()
    {
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);

        await _recording.PauseFromNotificationAsync(Cancel);
        await _recording.WhenIdleAsync(Cancel);
        Assert.Equal(WorkoutSessionState.Paused, (await _sessions.FindAsync(sessionId, Cancel))!.State);

        await _recording.ResumeFromNotificationAsync(Cancel);
        await _recording.WhenIdleAsync(Cancel);
        Assert.Equal(WorkoutSessionState.Active, (await _sessions.FindAsync(sessionId, Cancel))!.State);
        Assert.Equal([WorkoutSessionState.Active, WorkoutSessionState.Paused, WorkoutSessionState.Active], _notifications.Shown);
    }

    [Fact]
    public async Task APauseFromTheNotificationDuringAFinishChangesNothing()
    {
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);

        SessionCommandResult result = await FinishWithAPauseFromTheNotificationAsync(sessionId);
        await _recording.WhenIdleAsync(Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(WorkoutSessionState.Completed, (await _sessions.FindAsync(sessionId, Cancel))!.State);
        Assert.Equal([WorkoutSessionState.Active, null], _notifications.Shown);
    }

    [Fact]
    public async Task AFinishOfASessionThatDoesNotRecordEndsItsLedgerWithTheInterruption()
    {
        await new HeartRateStore(_store).SavePreferredAsync(s_strap, Cancel);
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);
        _clock.Advance(TimeSpan.FromSeconds(1));
        _source.Current.OnMeasurement([0x06, 120]);
        await _capture.WhenIdleAsync(Cancel);

        // A new process finishes the session with no start of the recording, as the recovery question does.
        _clock.Advance(TimeSpan.FromMinutes(5));
        SqliteWorkoutStore reopened = SqliteWorkoutStore.Open(_database.Path, _logger);
        ScriptedHeartRateSource source = new();
        HeartRateCapture capture = new(source, new HeartRateStore(reopened), _clock, new SilentCaptureListener());
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable disposeCapture = capture.ConfigureAwait(false);
        using WorkoutRecording recording = new(new WorkoutSessionCommands(reopened, _clock), capture, new FakeNotificationController(), new FakeScreenWake());

        SessionCommandResult result = await recording.FinishAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(0, source.Attempts);
        HeartRateEntry[] ledger = [.. await new HeartRateStore(reopened).ReadAsync(sessionId, Cancel)];
        Assert.Equal(
            [HeartRateEntryKind.Sample, HeartRateEntryKind.Interrupted, HeartRateEntryKind.Stopped],
            ledger.Skip(ledger.Length - 3).Select(static entry => entry.Kind));
        Assert.Equal(T0.AddMinutes(5).AddSeconds(1), ledger[^1].Receipt.Utc);

        // The finish queues a sync that reads the store. It ends before the recording and the folder go.
        await recording.WhenIdleAsync(Cancel);
    }

    [Fact]
    public async Task ASyncLaterShowsTheRecordedSessionAgainForAPermissionThatChanged()
    {
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);

        _recording.SyncLater();
        await _recording.WhenIdleAsync(Cancel);

        Assert.Equal(sessionId, _recording.SessionId);
        Assert.Equal([WorkoutSessionState.Active, WorkoutSessionState.Active], _notifications.Shown);
    }

    [Fact]
    public async Task ASyncLaterDoesNotRecordAnUnfinishedWorkoutThatTheUserDidNotResume()
    {
        await new HeartRateStore(_store).SavePreferredAsync(s_strap, Cancel);
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);
        await _capture.WhenIdleAsync(Cancel);

        // A new process: the recovery card shows, and the user answers a Bluetooth permission request.
        SqliteWorkoutStore reopened = SqliteWorkoutStore.Open(_database.Path, _logger);
        FakeNotificationController notifications = new();
        ScriptedHeartRateSource source = new();
        HeartRateCapture capture = new(source, new HeartRateStore(reopened), _clock, new SilentCaptureListener());
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable disposeCapture = capture.ConfigureAwait(false);
        using WorkoutRecording recording = new(new WorkoutSessionCommands(reopened, _clock), capture, notifications, new FakeScreenWake());

        recording.SyncLater();
        await recording.WhenIdleAsync(Cancel);

        Assert.Null(recording.SessionId);
        Assert.Empty(notifications.Shown);
        Assert.Equal(0, source.Attempts);
        Assert.DoesNotContain(await new HeartRateStore(reopened).ReadAsync(sessionId, Cancel), static entry => entry.Kind == HeartRateEntryKind.Interrupted);
    }

    [Fact]
    public async Task ASyncWithNoOpenSessionShowsNothingAndRecordsNothing()
    {
        await _recording.SyncAsync(Cancel);

        Assert.Null(_recording.SessionId);
        Assert.Empty(_notifications.Shown);
        Assert.Equal(HeartRateStatus.Idle, _capture.State.Status);
    }

    [Fact]
    public async Task TheScreenStaysOnWhileTheWorkoutIsActiveAndNotWhilePaused()
    {
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);
        Assert.Equal([true], _screen.Changes);

        _ = await _sessions.PauseAsync(sessionId, Cancel);
        await _recording.WhenIdleAsync(Cancel);
        Assert.Equal([true, false], _screen.Changes);

        _ = await _sessions.ResumeAsync(sessionId, Cancel);
        await _recording.WhenIdleAsync(Cancel);
        Assert.Equal([true, false, true], _screen.Changes);
    }

    [Fact]
    public async Task AChangeOfTheActiveWorkoutKeepsTheScreenOnWithNoNewChange()
    {
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);

        _recording.SyncLater();
        await _recording.WhenIdleAsync(Cancel);

        Assert.Equal(sessionId, _recording.SessionId);
        Assert.Equal([true], _screen.Changes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FinishAndDiscardLetTheScreenTurnOff(bool finish)
    {
        Guid sessionId = (await _sessions.StartAsync(Cancel)).Session!.Id;
        await _recording.WhenIdleAsync(Cancel);

        _ = finish
            ? await _recording.FinishAsync(sessionId, Cancel)
            : await _recording.DiscardAsync(sessionId, Cancel);
        await _recording.WhenIdleAsync(Cancel);

        Assert.Equal([true, false], _screen.Changes);
    }

    [Fact]
    public async Task ASyncWithNoOpenSessionLeavesTheScreenAlone()
    {
        await _recording.SyncAsync(Cancel);

        Assert.Empty(_screen.Changes);
    }

    /// <summary>Starts a finish, and a Pause of the notification before the finish completes.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The result of the finish.</returns>
    private async Task<SessionCommandResult> FinishWithAPauseFromTheNotificationAsync(Guid sessionId)
    {
        Task<SessionCommandResult> finish = _recording.FinishAsync(sessionId, Cancel);
        Task pause = _recording.PauseFromNotificationAsync(Cancel);
        SessionCommandResult result = await finish.ConfigureAwait(false);
        await pause.ConfigureAwait(false);
        return result;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
}
