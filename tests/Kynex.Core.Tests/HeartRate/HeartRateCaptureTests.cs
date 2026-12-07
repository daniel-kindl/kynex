using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Xunit;

namespace Kynex.Core.Tests.HeartRate;

/// <summary>
/// R-014 to R-017: Kynex records heart rate from one standard HRS sensor. It stores each observation with the phone
/// receipt time and the source, marks each gap, and never shows an old value as live.
/// </summary>
public sealed class HeartRateCaptureTests : IAsyncDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");
    private static readonly HeartRateSensor s_watch = new("11:22:33:44:55:66", "Watch");
    private static readonly Guid s_session = Guid.NewGuid();
    private static readonly TimeSpan s_noHang = TimeSpan.FromSeconds(5);

    private readonly ManualTimeProvider _clock = new(T0);
    private readonly FakeHeartRateSource _source;
    private readonly FakeHeartRateStore _store = new();
    private readonly RecordingCaptureListener _listener = new();
    private readonly HeartRateCapture _capture;

    public HeartRateCaptureTests()
    {
        _source = new FakeHeartRateSource(_clock);
        _capture = new HeartRateCapture(_source, _store, _clock, _listener);
    }

    public ValueTask DisposeAsync()
    {
        return _capture.DisposeAsync();
    }

    [Fact]
    public async Task AStartConnectsToThePreferredSensorAndStoresEachNotificationInOrderWithItsReceipt()
    {
        _store.Preferred = s_strap;

        await _capture.StartAsync(s_session, Cancel);
        Assert.Equal(HeartRateStatus.Connecting, _capture.State.Status);
        Assert.Equal(s_strap, Assert.Single(_source.Attempts).Sensor);

        _source.LastAttempt.Succeed();
        await _capture.WhenIdleAsync(Cancel);
        Assert.Equal(HeartRateStatus.Connected, _capture.State.Status);
        Assert.Null(_capture.State.BeatsPerMinute);

        _clock.Advance(TimeSpan.FromSeconds(1));
        _source.LastAttempt.Notify(0x06, 120);
        _clock.Advance(TimeSpan.FromSeconds(1));
        _source.LastAttempt.Notify(0x01, 0x2C, 0x01);
        await _capture.WhenIdleAsync(Cancel);

        HeartRateEntry[] ledger = [.. _store.Ledger(s_session)];
        Assert.Equal([HeartRateEntryKind.Connected, HeartRateEntryKind.Sample, HeartRateEntryKind.Sample], ledger.Select(static entry => entry.Kind));
        Assert.All(ledger, static entry => Assert.Equal(s_strap, entry.Sensor));
        Assert.Equal(120, ledger[1].BeatsPerMinute);
        Assert.Equal(SensorContact.Detected, ledger[1].Contact);
        Assert.Equal(T0.AddSeconds(1), ledger[1].Receipt.Utc);
        Assert.Equal(TimeSpan.FromSeconds(1), ledger[1].Receipt.Elapsed);
        Assert.Equal(300, ledger[2].BeatsPerMinute);
        Assert.Equal(T0.AddSeconds(2), ledger[2].Receipt.Utc);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Live, s_strap, 300), _capture.State);
    }

    [Fact]
    public async Task ANotificationBeforeTheConnectResultIsStoredAfterTheConnectedEvent()
    {
        _store.Preferred = s_strap;
        await _capture.StartAsync(s_session, Cancel);

        _clock.Advance(TimeSpan.FromSeconds(1));
        _source.LastAttempt.Notify(0x06, 101);
        _source.LastAttempt.Notify(0x06, 102);
        await _capture.WhenIdleAsync(Cancel);
        Assert.Empty(_store.Ledger(s_session));
        _clock.Advance(TimeSpan.FromMilliseconds(7));
        _source.LastAttempt.Succeed();
        await _capture.WhenIdleAsync(Cancel);

        HeartRateEntry[] ledger = [.. _store.Ledger(s_session)];
        Assert.Equal([HeartRateEntryKind.Connected, HeartRateEntryKind.Sample, HeartRateEntryKind.Sample], ledger.Select(static entry => entry.Kind));
        Assert.Equal([101, 102], ledger.Skip(1).Select(static entry => entry.BeatsPerMinute!.Value));
        Assert.Equal(T0.AddSeconds(1), ledger[1].Receipt.Utc);

        // The sensor was connected before it sent the first notification, so the ledger time never goes back.
        Assert.Equal(ledger[1].Receipt, ledger[0].Receipt);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Live, s_strap, 102), _capture.State);
    }

    [Fact]
    public async Task ANotificationBeforeAFailedConnectIsDropped()
    {
        _store.Preferred = s_strap;
        await _capture.StartAsync(s_session, Cancel);

        _source.LastAttempt.Notify(0x06, 101);
        _source.LastAttempt.Fail();
        await _capture.WhenIdleAsync(Cancel);

        Assert.Empty(_store.Ledger(s_session));
        Assert.Equal(HeartRateStatus.Connecting, _capture.State.Status);
    }

    [Fact]
    public async Task TheReceiptTimeIsTheTimeOfTheNotificationNotTheTimeOfTheWrite()
    {
        await ConnectAsync(s_strap);

        _clock.Advance(TimeSpan.FromSeconds(3));
        _source.LastAttempt.Notify(0x00, 100);
        _clock.Advance(TimeSpan.FromSeconds(30));
        await _capture.WhenIdleAsync(Cancel);

        Assert.Equal(T0.AddSeconds(3), _store.Ledger(s_session)[^1].Receipt.Utc);
    }

    [Fact]
    public async Task TheCountsGiveTheRecordingSoFarAndStartAgainForTheNextSession()
    {
        Assert.Equal(new HeartRateCounts(Valid: 0, Invalid: 0, Stored: 0, ConnectAttempts: 0), _capture.Counts);
        await ConnectAsync(s_strap);

        _source.LastAttempt.Notify(0x00, 90);
        _source.LastAttempt.Notify(0x01, 0x10);
        _source.LastAttempt.Notify(0x00, 91);
        await _capture.WhenIdleAsync(Cancel);
        Assert.Equal(new HeartRateCounts(Valid: 2, Invalid: 1, Stored: 2, ConnectAttempts: 1), _capture.Counts);

        await _capture.StartAsync(Guid.NewGuid(), Cancel);
        Assert.Equal(0, _capture.Counts.Valid);
        Assert.Equal(1, _capture.Counts.ConnectAttempts);
    }

    [Fact]
    public async Task ATruncatedPayloadGivesNoSampleAndCountsAsInvalid()
    {
        await ConnectAsync(s_strap);

        _source.LastAttempt.Notify(0x01, 0x10);
        _source.LastAttempt.Notify();
        _source.LastAttempt.Notify(0x00, 90);
        await _capture.StopAsync(Cancel);

        Assert.Equal(1, _store.Ledger(s_session).Count(static entry => entry.Kind == HeartRateEntryKind.Sample));
        Assert.Equal(new HeartRateCounts(Valid: 1, Invalid: 2, Stored: 1, ConnectAttempts: 1), Assert.Single(_listener.Stops));
    }

    [Fact]
    public async Task WithNoPreferredSensorTheStatusIsNoSensorAndNothingConnects()
    {
        await _capture.StartAsync(s_session, Cancel);

        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.NoSensor, Sensor: null, BeatsPerMinute: null), _capture.State);
        Assert.Empty(_source.Attempts);
        Assert.Empty(_store.Ledger(s_session));
    }

    [Fact]
    public async Task AfterFiveSecondsWithNoSampleTheValueIsStaleAndTheNextSampleEndsIt()
    {
        await ConnectAsync(s_strap);
        _source.LastAttempt.Notify(0x00, 130);
        await _capture.WhenIdleAsync(Cancel);

        _clock.Advance(TimeSpan.FromSeconds(4.9));
        await _capture.TickAsync(Cancel);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Live, s_strap, 130), _capture.State);

        _clock.Advance(TimeSpan.FromSeconds(0.1));
        await _capture.TickAsync(Cancel);
        await _capture.TickAsync(Cancel);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Stale, s_strap, BeatsPerMinute: null), _capture.State);
        _ = Assert.Single(_store.Ledger(s_session), static entry => entry.Kind == HeartRateEntryKind.Stale);
        Assert.Equal(T0.AddSeconds(5), _store.Ledger(s_session)[^1].Receipt.Utc);

        _source.LastAttempt.Notify(0x00, 131);
        await _capture.WhenIdleAsync(Cancel);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Live, s_strap, 131), _capture.State);
    }

    [Fact]
    public async Task AConnectedSensorThatSendsNothingForFiveSecondsIsStale()
    {
        await ConnectAsync(s_strap);

        _clock.Advance(TimeSpan.FromSeconds(5));
        await _capture.TickAsync(Cancel);

        Assert.Equal(HeartRateStatus.Stale, _capture.State.Status);
    }

    [Theory]
    [InlineData(0x02, 0)]
    [InlineData(0x04, 80)]
    [InlineData(0x06, 19)]
    public async Task AValueWithNoContactOrOutsideTheHumanRangeIsStoredButNotShown(byte flags, byte value)
    {
        await ConnectAsync(s_strap);

        _source.LastAttempt.Notify(flags, value);
        await _capture.WhenIdleAsync(Cancel);

        Assert.Equal(value, _store.Ledger(s_session)[^1].BeatsPerMinute);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.NoContact, s_strap, BeatsPerMinute: null), _capture.State);
    }

    [Fact]
    public async Task ADisconnectWritesAGapAndTheFirstReconnectAttemptStartsAtOnce()
    {
        await ConnectAsync(s_strap);
        _source.LastAttempt.Notify(0x00, 120);
        _clock.Advance(TimeSpan.FromSeconds(2));

        _source.LastAttempt.Disconnect();
        await _capture.WhenIdleAsync(Cancel);

        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Reconnecting, s_strap, BeatsPerMinute: null), _capture.State);
        Assert.Equal(2, _source.Attempts.Count);
        Assert.Equal(T0.AddSeconds(2), _source.LastAttempt.StartedUtc);
        Assert.Equal(s_strap, _source.LastAttempt.Sensor);
        Assert.Equal(
            [HeartRateEntryKind.Disconnected, HeartRateEntryKind.Reconnecting],
            _store.Ledger(s_session).TakeLast(2).Select(static entry => entry.Kind));
    }

    /// <summary>PERF-001 (AC-039): the reconnect time runs from the moment the capture handles the lost link to the issued attempt.</summary>
    [Fact]
    public async Task TheFirstReconnectAttemptReportsTheTimeFromTheLostLink()
    {
        await ConnectAsync(s_strap);
        _store.OnAppend = () => _clock.Advance(TimeSpan.FromMilliseconds(30));

        _source.LastAttempt.Disconnect();
        await _capture.WhenIdleAsync(Cancel);

        Assert.Equal([TimeSpan.FromMilliseconds(60)], _listener.ReconnectAttempts);
    }

    [Fact]
    public async Task TheReconnectTimeStartsAtTheDisconnectCallbackNotWhenTheQueueGetsToIt()
    {
        await ConnectAsync(s_strap);
        using ManualResetEventSlim gate = new(initialState: false);
        _store.OnAppend = () => gate.Wait(TestContext.Current.CancellationToken);
        _source.LastAttempt.Notify(0x00, 120);

        _source.LastAttempt.Disconnect();
        _clock.Advance(TimeSpan.FromMilliseconds(500));
        gate.Set();
        await _capture.WhenIdleAsync(Cancel);

        Assert.Equal([TimeSpan.FromMilliseconds(500)], _listener.ReconnectAttempts);
    }

    [Fact]
    public async Task AnAttemptAfterBluetoothCameBackIsNotATimedReconnect()
    {
        await ConnectAsync(s_strap);
        _source.Availability = HeartRateAvailability.BluetoothOff;
        _clock.Advance(TimeSpan.FromSeconds(1));
        await _capture.TickAsync(Cancel);

        _clock.Advance(TimeSpan.FromMinutes(3));
        _source.Availability = HeartRateAvailability.Available;
        await _capture.TickAsync(Cancel);

        Assert.Equal(2, _source.Attempts.Count);
        Assert.Empty(_listener.ReconnectAttempts);
    }

    [Fact]
    public async Task ARetryAfterAFailedReconnectIsNotAFirstReconnectAttempt()
    {
        await ConnectAsync(s_strap);
        _source.LastAttempt.Disconnect();
        await _capture.WhenIdleAsync(Cancel);
        _source.LastAttempt.Fail();
        await _capture.WhenIdleAsync(Cancel);

        _clock.Advance(TimeSpan.FromSeconds(5));
        await _capture.TickAsync(Cancel);

        Assert.Equal(3, _source.Attempts.Count);
        _ = Assert.Single(_listener.ReconnectAttempts);
    }

    [Theory]
    [InlineData(HeartRateAvailability.BluetoothOff, HeartRateStatus.BluetoothOff, HeartRateEntryKind.BluetoothOff)]
    [InlineData(HeartRateAvailability.PermissionDenied, HeartRateStatus.PermissionDenied, HeartRateEntryKind.PermissionDenied)]
    public async Task ASourceThatBecomesUnavailableWithNoDisconnectClosesTheLinkAndReconnectsWhenAvailable(
        HeartRateAvailability availability,
        HeartRateStatus status,
        HeartRateEntryKind kind)
    {
        await ConnectAsync(s_strap);
        _source.LastAttempt.Notify(0x00, 120);
        FakeConnectAttempt silent = _source.LastAttempt;

        _source.Availability = availability;
        _clock.Advance(TimeSpan.FromSeconds(1));
        await _capture.TickAsync(Cancel);

        Assert.True(silent.Disposed);
        Assert.Equal(new HeartRateCaptureState(status, s_strap, BeatsPerMinute: null), _capture.State);
        Assert.Equal(
            [HeartRateEntryKind.Disconnected, kind],
            _store.Ledger(s_session).TakeLast(2).Select(static entry => entry.Kind));

        _source.Availability = HeartRateAvailability.Available;
        await _capture.TickAsync(Cancel);
        Assert.Equal(HeartRateStatus.Connecting, _capture.State.Status);
        Assert.Equal(2, _source.Attempts.Count);
    }

    [Fact]
    public async Task ALinkThatStaysSilentForFifteenSecondsIsClosedAndReconnected()
    {
        await ConnectAsync(s_strap);
        _source.LastAttempt.Notify(0x00, 120);
        FakeConnectAttempt silent = _source.LastAttempt;

        _clock.Advance(TimeSpan.FromSeconds(14.9));
        await _capture.TickAsync(Cancel);
        Assert.Equal(HeartRateStatus.Stale, _capture.State.Status);
        Assert.False(silent.Disposed);

        _clock.Advance(TimeSpan.FromSeconds(0.1));
        await _capture.TickAsync(Cancel);

        Assert.True(silent.Disposed);
        Assert.Equal(HeartRateStatus.Reconnecting, _capture.State.Status);
        Assert.Equal(2, _source.Attempts.Count);
        Assert.Equal(
            [HeartRateEntryKind.Stale, HeartRateEntryKind.Disconnected, HeartRateEntryKind.Reconnecting],
            _store.Ledger(s_session).TakeLast(3).Select(static entry => entry.Kind));

        silent.Notify(0x00, 99);
        await _capture.WhenIdleAsync(Cancel);
        Assert.DoesNotContain(_store.Ledger(s_session), static entry => entry.BeatsPerMinute == 99);
    }

    [Fact]
    public async Task AFailedReconnectIsTriedAgainFiveSecondsAfterTheAttemptBefore()
    {
        await ConnectAsync(s_strap);
        _source.LastAttempt.Disconnect();
        await _capture.WhenIdleAsync(Cancel);

        _source.LastAttempt.Fail();
        await _capture.WhenIdleAsync(Cancel);
        _clock.Advance(TimeSpan.FromSeconds(4.9));
        await _capture.TickAsync(Cancel);
        Assert.Equal(2, _source.Attempts.Count);

        _clock.Advance(TimeSpan.FromSeconds(0.1));
        await _capture.TickAsync(Cancel);
        Assert.Equal(3, _source.Attempts.Count);
        Assert.Equal(HeartRateStatus.Reconnecting, _capture.State.Status);

        _source.LastAttempt.Succeed();
        await _capture.WhenIdleAsync(Cancel);
        Assert.Equal(HeartRateStatus.Connected, _capture.State.Status);
        _ = Assert.Single(_store.Ledger(s_session), static entry => entry.Kind == HeartRateEntryKind.Reconnecting);
        Assert.Equal(HeartRateEntryKind.Connected, _store.Ledger(s_session)[^1].Kind);
        Assert.Equal(s_strap, _store.Ledger(s_session)[^1].Sensor);
        Assert.Equal([HeartRateConnectOutcome.Connected, HeartRateConnectOutcome.Failed, HeartRateConnectOutcome.Connected], _listener.Connections);
    }

    [Fact]
    public async Task AManualOverrideClosesTheOldSensorAndOnlyTheNewOneDeliversSamples()
    {
        await ConnectAsync(s_strap);
        FakeConnectAttempt old = _source.LastAttempt;

        await _capture.SelectAsync(s_watch, Cancel);
        Assert.True(old.Disposed);
        Assert.Equal(s_watch, _store.Preferred);
        Assert.Equal(s_watch, _source.LastAttempt.Sensor);
        _source.LastAttempt.Succeed();
        old.Notify(0x00, 150);
        _source.LastAttempt.Notify(0x00, 95);
        await _capture.WhenIdleAsync(Cancel);

        HeartRateEntry[] ledger = [.. _store.Ledger(s_session)];
        Assert.Equal(
            [HeartRateEntryKind.Connected, HeartRateEntryKind.SourceChanged, HeartRateEntryKind.Connected, HeartRateEntryKind.Sample],
            ledger.Select(static entry => entry.Kind));
        Assert.Equal(s_watch, ledger[1].Sensor);
        Assert.Equal(95, ledger[3].BeatsPerMinute);
        Assert.Equal(s_watch, ledger[3].Sensor);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Live, s_watch, 95), _capture.State);
    }

    [Fact]
    public async Task ASelectionWithNoRecordingOnlySavesThePreferredSensor()
    {
        await _capture.SelectAsync(s_watch, Cancel);

        Assert.Equal(s_watch, _store.Preferred);
        Assert.Empty(_source.Attempts);
        Assert.Equal(HeartRateStatus.Idle, _capture.State.Status);
    }

    [Fact]
    public async Task ASelectionOfTheActiveSensorChangesNothing()
    {
        await ConnectAsync(s_strap);

        await _capture.SelectAsync(s_strap, Cancel);

        _ = Assert.Single(_source.Attempts);
        Assert.False(_source.LastAttempt.Disposed);
        Assert.DoesNotContain(_store.Ledger(s_session), static entry => entry.Kind == HeartRateEntryKind.SourceChanged);
    }

    [Fact]
    public async Task ForgettingTheSensorStopsItAndTheWorkoutHasNoSensor()
    {
        await ConnectAsync(s_strap);

        await _capture.ForgetAsync(Cancel);

        Assert.Null(_store.Preferred);
        Assert.True(_source.LastAttempt.Disposed);
        Assert.Equal(HeartRateEntryKind.Stopped, _store.Ledger(s_session)[^1].Kind);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.NoSensor, Sensor: null, BeatsPerMinute: null), _capture.State);
    }

    [Theory]
    [InlineData(HeartRateAvailability.PermissionDenied, HeartRateStatus.PermissionDenied, HeartRateEntryKind.PermissionDenied)]
    [InlineData(HeartRateAvailability.BluetoothOff, HeartRateStatus.BluetoothOff, HeartRateEntryKind.BluetoothOff)]
    public async Task AnUnavailableSourceIsShownAndWrittenOnceAndTheCaptureStartsWhenItIsAvailable(
        HeartRateAvailability availability,
        HeartRateStatus status,
        HeartRateEntryKind kind)
    {
        _store.Preferred = s_strap;
        _source.Availability = availability;

        await _capture.StartAsync(s_session, Cancel);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await _capture.TickAsync(Cancel);

        Assert.Equal(new HeartRateCaptureState(status, s_strap, BeatsPerMinute: null), _capture.State);
        Assert.Empty(_source.Attempts);
        Assert.Equal(kind, Assert.Single(_store.Ledger(s_session)).Kind);

        _source.Availability = HeartRateAvailability.Available;
        await _capture.TickAsync(Cancel);
        Assert.Equal(HeartRateStatus.Connecting, _capture.State.Status);
        _ = Assert.Single(_source.Attempts);
    }

    [Fact]
    public async Task APermissionThatIsRevokedDuringAnOutageStopsTheReconnectAttempts()
    {
        await ConnectAsync(s_strap);
        _source.LastAttempt.Disconnect();
        await _capture.WhenIdleAsync(Cancel);
        _source.LastAttempt.Fail();
        await _capture.WhenIdleAsync(Cancel);

        _source.Availability = HeartRateAvailability.PermissionDenied;
        _clock.Advance(TimeSpan.FromSeconds(5));
        await _capture.TickAsync(Cancel);

        Assert.Equal(2, _source.Attempts.Count);
        Assert.Equal(HeartRateStatus.PermissionDenied, _capture.State.Status);
        Assert.Equal(HeartRateEntryKind.PermissionDenied, _store.Ledger(s_session)[^1].Kind);
    }

    [Fact]
    public async Task StopWritesTheEndClosesTheSensorAndReportsTheCounts()
    {
        await ConnectAsync(s_strap);
        _source.LastAttempt.Notify(0x00, 120);

        await _capture.StopAsync(Cancel);

        Assert.True(_source.LastAttempt.Disposed);
        Assert.Equal(HeartRateEntryKind.Stopped, _store.Ledger(s_session)[^1].Kind);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Idle, Sensor: null, BeatsPerMinute: null), _capture.State);
        Assert.Equal(new HeartRateCounts(Valid: 1, Invalid: 0, Stored: 1, ConnectAttempts: 1), Assert.Single(_listener.Stops));
    }

    [Fact]
    public async Task AConnectionThatCompletesAfterTheStopIsClosedAndWritesNothing()
    {
        _store.Preferred = s_strap;
        await _capture.StartAsync(s_session, Cancel);
        await _capture.StopAsync(Cancel);

        _source.LastAttempt.Succeed();
        await _capture.WhenIdleAsync(Cancel);

        Assert.True(_source.LastAttempt.Disposed);
        Assert.Equal([HeartRateEntryKind.Stopped], _store.Ledger(s_session).Select(static entry => entry.Kind));
        Assert.Equal(HeartRateStatus.Idle, _capture.State.Status);
    }

    [Fact]
    public async Task AStartForAnotherSessionEndsTheLedgerOfTheFirstSession()
    {
        await ConnectAsync(s_strap);
        Guid next = Guid.NewGuid();

        await _capture.StartAsync(next, Cancel);
        _source.LastAttempt.Succeed();
        await _capture.WhenIdleAsync(Cancel);

        Assert.Equal(HeartRateEntryKind.Stopped, _store.Ledger(s_session)[^1].Kind);
        Assert.Equal(HeartRateEntryKind.Connected, _store.Ledger(next)[^1].Kind);
    }

    [Fact]
    public async Task ASecondStartForTheSameSessionChangesNothing()
    {
        await ConnectAsync(s_strap);

        await _capture.StartAsync(s_session, Cancel);

        _ = Assert.Single(_source.Attempts);
        Assert.Equal(HeartRateStatus.Connected, _capture.State.Status);
    }

    [Fact]
    public async Task AStoreFailureDoesNotStopTheCapture()
    {
        await ConnectAsync(s_strap);
        _store.FailNextAppends = 1;

        _source.LastAttempt.Notify(0x00, 120);
        _source.LastAttempt.Notify(0x00, 121);
        await _capture.WhenIdleAsync(Cancel);

        Assert.Equal(1, _listener.StoreFailures);
        Assert.Equal(121, _store.Ledger(s_session)[^1].BeatsPerMinute);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Live, s_strap, 121), _capture.State);
    }

    [Fact]
    public async Task EachStatusChangeIsReportedOnceAndRaisesTheStateEvent()
    {
        int raised = 0;
        _capture.StateChanged += (_, _) => Interlocked.Increment(ref raised);

        await ConnectAsync(s_strap);
        _source.LastAttempt.Notify(0x00, 120);
        _source.LastAttempt.Notify(0x00, 121);
        await _capture.StopAsync(Cancel);

        Assert.Equal(
            [
                (HeartRateStatus.Idle, HeartRateStatus.Connecting),
                (HeartRateStatus.Connecting, HeartRateStatus.Connected),
                (HeartRateStatus.Connected, HeartRateStatus.Live),
                (HeartRateStatus.Live, HeartRateStatus.Idle),
            ],
            _listener.StatusChanges);
        Assert.Equal(5, raised);
    }

    [Fact]
    public async Task ALiveValueIsNotShownFiveSecondsAfterTheSampleEvenBeforeTheNextCheck()
    {
        await ConnectAsync(s_strap);
        _source.LastAttempt.Notify(0x00, 130);
        await _capture.WhenIdleAsync(Cancel);

        _clock.Advance(TimeSpan.FromSeconds(4.9));
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Live, s_strap, 130), _capture.State);

        _clock.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Stale, s_strap, BeatsPerMinute: null), _capture.State);
    }

    [Fact]
    public async Task ALateDisconnectOfTheOldSensorDoesNotCloseTheNewOne()
    {
        await ConnectAsync(s_strap);
        FakeConnectAttempt old = _source.LastAttempt;
        await _capture.SelectAsync(s_watch, Cancel);
        _source.LastAttempt.Succeed();
        await _capture.WhenIdleAsync(Cancel);

        old.Disconnect();
        await _capture.WhenIdleAsync(Cancel);

        Assert.False(_source.LastAttempt.Disposed);
        Assert.Equal(new HeartRateCaptureState(HeartRateStatus.Connected, s_watch, BeatsPerMinute: null), _capture.State);
        Assert.DoesNotContain(_store.Ledger(s_session), static entry => entry.Kind == HeartRateEntryKind.Disconnected);
    }

    [Fact]
    public async Task AFaultWhileTheCaptureHandlesANotificationIsReportedAndTheCaptureGoesOn()
    {
        await ConnectAsync(s_strap);
        _capture.StateChanged += ThrowWhenLive;
        _source.LastAttempt.Notify(0x00, 120);
        await _capture.WhenIdleAsync(Cancel).WaitAsync(s_noHang, TimeProvider.System, Cancel);
        _capture.StateChanged -= ThrowWhenLive;

        await _capture.StopAsync(Cancel).WaitAsync(s_noHang, TimeProvider.System, Cancel);

        _ = Assert.IsType<InvalidOperationException>(Assert.Single(_listener.Faults));
        Assert.Equal(HeartRateEntryKind.Stopped, _store.Ledger(s_session)[^1].Kind);
        Assert.Equal(HeartRateStatus.Idle, _capture.State.Status);

        void ThrowWhenLive(object? sender, EventArgs e)
        {
            if (_capture.State.Status == HeartRateStatus.Live)
            {
                throw new InvalidOperationException("The test handler failed.");
            }
        }
    }

    [Fact]
    public async Task ASensorThatFailsToCloseStillStopsAndTheFaultIsReported()
    {
        await ConnectAsync(s_strap);
        _source.LastAttempt.ThrowOnDispose = true;

        await _capture.StopAsync(Cancel).WaitAsync(s_noHang, TimeProvider.System, Cancel);

        _ = Assert.IsType<InvalidOperationException>(Assert.Single(_listener.Faults));
        Assert.Equal(HeartRateEntryKind.Stopped, _store.Ledger(s_session)[^1].Kind);
        Assert.Equal(HeartRateStatus.Idle, _capture.State.Status);
    }

    [Fact]
    public async Task AConnectAttemptThatThrowsIsAFailedAttemptAndTheFaultIsReported()
    {
        _store.Preferred = s_strap;
        await _capture.StartAsync(s_session, Cancel);

        _source.LastAttempt.Throw(new InvalidOperationException("The test source failed."));
        await _capture.WhenIdleAsync(Cancel);

        Assert.Equal([HeartRateConnectOutcome.Failed], _listener.Connections);
        _ = Assert.IsType<InvalidOperationException>(Assert.Single(_listener.Faults));
        Assert.Equal(HeartRateStatus.Connecting, _capture.State.Status);
    }

    [Fact]
    public async Task AFaultDuringTheCheckIsReportedAndDoesNotFailTheCheck()
    {
        await ConnectAsync(s_strap);
        _source.AvailabilityFault = new InvalidOperationException("The test source failed.");

        await _capture.TickAsync(Cancel);

        _ = Assert.IsType<InvalidOperationException>(Assert.Single(_listener.Faults));
        _source.AvailabilityFault = null;
        await _capture.StopAsync(Cancel).WaitAsync(s_noHang, TimeProvider.System, Cancel);
        Assert.Equal(HeartRateEntryKind.Stopped, _store.Ledger(s_session)[^1].Kind);
    }

    [Fact]
    public async Task AConnectionThatCompletesAfterTheCaptureIsDisposedIsClosed()
    {
        _store.Preferred = s_strap;
        await _capture.StartAsync(s_session, Cancel);
        FakeConnectAttempt pending = _source.LastAttempt;
        await _capture.DisposeAsync();

        pending.Succeed();

        Assert.True(SpinWait.SpinUntil(() => pending.Disposed, s_noHang));
    }

    [Fact]
    public async Task AStoreThatKeepsFailingIsReportedOnceForEachOutage()
    {
        await ConnectAsync(s_strap);
        _store.FailNextAppends = 3;

        _source.LastAttempt.Notify(0x00, 120);
        _source.LastAttempt.Notify(0x00, 121);
        _source.LastAttempt.Notify(0x00, 122);
        await _capture.WhenIdleAsync(Cancel);
        Assert.Equal(1, _listener.StoreFailures);

        _source.LastAttempt.Notify(0x00, 123);
        await _capture.WhenIdleAsync(Cancel);
        _store.FailNextAppends = 1;
        _source.LastAttempt.Notify(0x00, 124);
        await _capture.WhenIdleAsync(Cancel);
        Assert.Equal(2, _listener.StoreFailures);
    }

    [Fact]
    public async Task FindListsTheAdvertisingSensors()
    {
        _source.Advertisers.AddRange([s_strap, s_watch]);

        HeartRateSensor[] found = await _capture.FindAsync(Cancel).ToArrayAsync(Cancel);

        Assert.Equal([s_strap, s_watch], found);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AStartAfterARecordingThatEndedWithNoStopWritesAnInterruptionBeforeItConnects()
    {
        await SeedAsync(
            HeartRateEntry.Event(HeartRateEntryKind.Connected, s_strap, new HeartRateReceipt(T0, TimeSpan.Zero)),
            HeartRateEntry.Sample(s_strap, 120, SensorContact.Detected, new HeartRateReceipt(T0.AddSeconds(1), TimeSpan.FromSeconds(1))));
        _clock.Advance(TimeSpan.FromSeconds(31));
        _store.Preferred = s_strap;

        await _capture.StartAsync(s_session, Cancel);
        _source.LastAttempt.Succeed();
        await _capture.WhenIdleAsync(Cancel);

        HeartRateEntry[] ledger = [.. _store.Ledger(s_session)];
        Assert.Equal(
            [HeartRateEntryKind.Connected, HeartRateEntryKind.Sample, HeartRateEntryKind.Interrupted, HeartRateEntryKind.Connected],
            ledger.Select(static entry => entry.Kind));
        Assert.Equal(120, ledger[1].BeatsPerMinute);
        Assert.Null(ledger[2].Sensor);
        Assert.Null(ledger[2].BeatsPerMinute);
        Assert.Equal(new HeartRateReceipt(T0.AddSeconds(31), TimeSpan.FromSeconds(31)), ledger[2].Receipt);
        Assert.Equal([TimeSpan.FromSeconds(30)], _listener.Interruptions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AStartAfterAStoppedOrEmptyLedgerWritesNoInterruption(bool stopped)
    {
        if (stopped)
        {
            await SeedAsync(HeartRateEntry.Event(HeartRateEntryKind.Stopped, s_strap, new HeartRateReceipt(T0, TimeSpan.Zero)));
        }

        _clock.Advance(TimeSpan.FromSeconds(10));
        await ConnectAsync(s_strap);

        Assert.DoesNotContain(_store.Ledger(s_session), static entry => entry.Kind == HeartRateEntryKind.Interrupted);
        Assert.Empty(_listener.Interruptions);
    }

    [Fact]
    public async Task AnInterruptionAcrossAPhoneRestartHasNoOutageTime()
    {
        // The last entry has a monotonic time of two hours after the boot before. The new boot is younger.
        await SeedAsync(HeartRateEntry.Sample(s_strap, 120, SensorContact.Detected, new HeartRateReceipt(T0.AddMinutes(-10), TimeSpan.FromHours(2))));

        await ConnectAsync(s_strap);

        Assert.Equal(HeartRateEntryKind.Interrupted, _store.Ledger(s_session)[1].Kind);
        Assert.Equal([null], _listener.Interruptions);
    }

    [Fact]
    public async Task AStartAfterTheBluetoothPermissionWasRevokedWritesTheInterruptionAndThenThePermissionDenial()
    {
        // Android ends the process when the user revokes a runtime permission, so the ledger ends with a sample.
        await SeedAsync(HeartRateEntry.Sample(s_strap, 120, SensorContact.Detected, new HeartRateReceipt(T0, TimeSpan.Zero)));
        _clock.Advance(TimeSpan.FromSeconds(5));
        _store.Preferred = s_strap;
        _source.Availability = HeartRateAvailability.PermissionDenied;

        await _capture.StartAsync(s_session, Cancel);

        Assert.Equal(
            [HeartRateEntryKind.Sample, HeartRateEntryKind.Interrupted, HeartRateEntryKind.PermissionDenied],
            _store.Ledger(s_session).Select(static entry => entry.Kind));
        Assert.Equal(HeartRateStatus.PermissionDenied, _capture.State.Status);
    }

    [Fact]
    public async Task AStartWithNoPreferredSensorStillWritesTheInterruption()
    {
        await SeedAsync(HeartRateEntry.Sample(s_strap, 120, SensorContact.Detected, new HeartRateReceipt(T0, TimeSpan.Zero)));

        await _capture.StartAsync(s_session, Cancel);

        Assert.Equal(HeartRateEntryKind.Interrupted, _store.Ledger(s_session)[^1].Kind);
        Assert.Equal(HeartRateStatus.NoSensor, _capture.State.Status);
    }

    private async Task SeedAsync(params HeartRateEntry[] entries)
    {
        foreach (HeartRateEntry entry in entries)
        {
            await _store.AppendAsync(s_session, entry, Cancel).ConfigureAwait(false);
        }
    }

    private async Task ConnectAsync(HeartRateSensor sensor)
    {
        _store.Preferred = sensor;
        await _capture.StartAsync(s_session, Cancel).ConfigureAwait(false);
        _source.LastAttempt.Succeed();
        await _capture.WhenIdleAsync(Cancel).ConfigureAwait(false);
    }
}
