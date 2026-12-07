using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.HeartRate;

/// <summary>
/// Records heart rate from one sensor for the open workout (R-014 to R-017). It connects to the preferred sensor,
/// stores each notification with the phone receipt time and the source, writes an event at each gap and reconnects
/// after a disconnect. A sensor problem never stops the workout. Kynex never fills a gap and never shows an old value
/// as live. One queue runs each change in order, so the ledger order is the order of receipt.
/// </summary>
public sealed class HeartRateCapture : IAsyncDisposable
{
    private static readonly TimeSpan s_staleAfter = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_retryAfter = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_silentLinkAfter = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan s_sameBootTolerance = TimeSpan.FromMinutes(1);

    private readonly IHeartRateSource _source;
    private readonly IHeartRateStore _store;
    private readonly TimeProvider _clock;
    private readonly IHeartRateCaptureListener _listener;
    private readonly Channel<Func<Task>> _queue = Channel.CreateUnbounded<Func<Task>>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Task _loop;
    private readonly List<(byte[] Payload, HeartRateReceipt Receipt)> _early = [];

    private Guid? _sessionId;
    private HeartRateSensor? _sensor;
    private IAsyncDisposable? _connection;
    private int _attempt;
    private bool _attemptPending;
    private TimeSpan _lastAttemptStart;

    /// <summary>The monotonic time at which the app learned of a lost link, until the first attempt after it starts.</summary>
    private TimeSpan? _linkLost;
    private TimeSpan _lastSample;
    private int _valid;
    private int _invalid;
    private int _stored;
    private int _connectAttempts;
    private bool _storeFailing;
    private HeartRateCaptureState _state = HeartRateCaptureState.Idle;
    private long _liveSampleTicks;

    /// <summary>Creates the capture. It records nothing until <see cref="StartAsync"/>.</summary>
    /// <param name="source">The sensors of the phone.</param>
    /// <param name="store">The ledger and the preferred sensor.</param>
    /// <param name="clock">The process clock. Its monotonic time also counts the time that the device sleeps.</param>
    /// <param name="listener">Receives the outcomes for the log.</param>
    public HeartRateCapture(IHeartRateSource source, IHeartRateStore store, TimeProvider clock, IHeartRateCaptureListener listener)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _listener = listener ?? throw new ArgumentNullException(nameof(listener));
        _loop = Task.Run(RunAsync, CancellationToken.None);
    }

    /// <summary>Occurs after the state changed. It can occur on any thread.</summary>
    public event EventHandler? StateChanged;

    /// <summary>
    /// Gets the state for the UI. A live value that is 5 seconds old or more shows as stale at once, also before the
    /// next check writes the stale event.
    /// </summary>
    public HeartRateCaptureState State
    {
        get
        {
            HeartRateCaptureState state = Volatile.Read(ref _state);
            bool old = state.Status == HeartRateStatus.Live
                && Now().Elapsed - TimeSpan.FromTicks(Volatile.Read(ref _liveSampleTicks)) >= s_staleAfter;
            return old ? state with { Status = HeartRateStatus.Stale, BeatsPerMinute = null } : state;
        }
    }

    /// <summary>
    /// Starts recording for a workout session with the preferred sensor. A start for the session that records
    /// changes nothing. A start for another session first stops the recording of the session before.
    /// </summary>
    /// <param name="sessionId">The open session.</param>
    /// <param name="cancellationToken">Stops the wait. The start can still complete.</param>
    /// <returns>A task that completes when the capture handled the start.</returns>
    public Task StartAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return EnqueueAsync(() => StartCoreAsync(sessionId), cancellationToken);
    }

    /// <summary>
    /// Saves a sensor as the preferred sensor. During a recording, it also replaces the active sensor: Kynex closes the
    /// old one, writes a source change and connects to the new one. Only one sensor is active.
    /// </summary>
    /// <param name="sensor">The sensor.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the capture handled the selection.</returns>
    /// <exception cref="WorkoutStoreException">The store could not save the preferred sensor.</exception>
    public Task SelectAsync(HeartRateSensor sensor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sensor);
        return EnqueueAsync(() => SelectCoreAsync(sensor), cancellationToken);
    }

    /// <summary>Forgets the preferred sensor. During a recording, it also stops the sensor. The workout goes on.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the capture handled the change.</returns>
    /// <exception cref="WorkoutStoreException">The store could not forget the preferred sensor.</exception>
    public Task ForgetAsync(CancellationToken cancellationToken)
    {
        return EnqueueAsync(ForgetCoreAsync, cancellationToken);
    }

    /// <summary>Stops the recording: writes the end of the ledger, closes the sensor and reports the counts.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the capture handled the stop.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        return EnqueueAsync(StopCoreAsync, cancellationToken);
    }

    /// <summary>
    /// Checks the time: marks a stale value, retries a failed connection and follows a change of the permissions or of
    /// Bluetooth. The host calls it about once a second.
    /// </summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the capture handled the check.</returns>
    /// <remarks>A fault during the check goes to the listener, so the task of a timer never faults.</remarks>
    public Task TickAsync(CancellationToken cancellationToken)
    {
        return EnqueueAsync(() => GuardAsync(TickCoreAsync), cancellationToken);
    }

    /// <summary>
    /// Ends the ledger of a session that ends. When the capture records the session, it stops as
    /// <see cref="StopAsync"/> does. Otherwise, when the ledger does not end with a stop, the recording before ended
    /// with no stop, for example because the process ended: the capture writes an interruption and a stop, with no new
    /// link (AC-020, invariant 5).
    /// </summary>
    /// <param name="sessionId">The session that ends.</param>
    /// <param name="cancellationToken">Stops the wait. The end still happens.</param>
    /// <returns>A task that completes when the ledger ends.</returns>
    public Task EndAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return EnqueueAsync(() => EndCoreAsync(sessionId), cancellationToken);
    }

    /// <summary>Waits until the capture handled each notification and each request that it received before.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the queue reached this point.</returns>
    public Task WhenIdleAsync(CancellationToken cancellationToken)
    {
        return EnqueueAsync(static () => Task.CompletedTask, cancellationToken);
    }

    /// <summary>
    /// Gets the counts of the recording so far, for the diagnostics of the recording service. A start for a new session
    /// sets them to zero. They hold no heart rate value.
    /// </summary>
    public HeartRateCounts Counts => new(Volatile.Read(ref _valid), Volatile.Read(ref _invalid), Volatile.Read(ref _stored), Volatile.Read(ref _connectAttempts));

    /// <summary>Reads the ledger of a session in the order of receipt, for example to show its gaps.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The entries.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<HeartRateEntry>> ReadLedgerAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return _store.ReadAsync(sessionId, cancellationToken);
    }

    /// <summary>Gets whether the phone can use a sensor now.</summary>
    public HeartRateAvailability Availability => _source.Availability;

    /// <summary>Reads the preferred sensor.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The sensor, or null when the user has not selected one.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<HeartRateSensor?> FindPreferredAsync(CancellationToken cancellationToken)
    {
        return _store.FindPreferredAsync(cancellationToken);
    }

    /// <summary>Finds the sensors that advertise the Heart Rate Service.</summary>
    /// <param name="cancellationToken">Ends the search.</param>
    /// <returns>The sensors, each one once.</returns>
    public IAsyncEnumerable<HeartRateSensor> FindAsync(CancellationToken cancellationToken)
    {
        return _source.FindAsync(cancellationToken);
    }

    /// <summary>Stops the queue and closes the sensor. It writes nothing.</summary>
    /// <returns>A task that completes when the queue stopped.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_queue.Writer.TryComplete())
        {
            await _loop.ConfigureAwait(false);
            await CloseAsync().ConfigureAwait(false);
            await _lifetime.CancelAsync().ConfigureAwait(false);
            _lifetime.Dispose();
        }
    }

    private async Task RunAsync()
    {
        await foreach (Func<Task> work in _queue.Reader.ReadAllAsync(CancellationToken.None).ConfigureAwait(false))
        {
            await GuardAsync(work).ConfigureAwait(false);
        }
    }

    /// <summary>Runs work and sends a fault to the listener, so that the queue goes on for the next work.</summary>
    /// <param name="work">The work.</param>
    /// <returns>A task that completes when the work ended. It never faults.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A notification, a platform close or a state handler can throw anything. The capture must go on.")]
    private async Task GuardAsync(Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _listener.OnFault(exception);
        }
    }

    private Task EnqueueAsync(Func<Task> work, CancellationToken cancellationToken)
    {
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ObjectDisposedException.ThrowIf(!Post(() => RunToAsync(work, done)), this);
        return done.Task.WaitAsync(cancellationToken);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The exception goes to the task of the caller. The queue must go on for the next work.")]
    private static async Task RunToAsync(Func<Task> work, TaskCompletionSource done)
    {
        try
        {
            await work().ConfigureAwait(false);
            done.SetResult();
        }
        catch (Exception exception)
        {
            done.SetException(exception);
        }
    }

    /// <summary>Puts work in the queue.</summary>
    /// <param name="work">The work.</param>
    /// <returns>False when the capture is disposed: the work does not run.</returns>
    private bool Post(Func<Task> work)
    {
        return _queue.Writer.TryWrite(work);
    }

    private async Task StartCoreAsync(Guid sessionId)
    {
        if (_sessionId == sessionId)
        {
            return;
        }

        await StopCoreAsync().ConfigureAwait(false);
        _sessionId = sessionId;
        _valid = 0;
        _invalid = 0;
        _stored = 0;
        _connectAttempts = 0;
        _storeFailing = false;
        _sensor = null;
        await MarkInterruptionAsync(sessionId).ConfigureAwait(false);
        _sensor = await _store.FindPreferredAsync(_lifetime.Token).ConfigureAwait(false);
        if (_sensor is null)
        {
            SetState(HeartRateStatus.NoSensor, beatsPerMinute: null);
            return;
        }

        await ConnectWhenAvailableAsync(HeartRateStatus.Connecting).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes an interruption when the ledger of the session does not end with a stop: the recording before ended with
    /// no stop, for example because the process ended (AC-020, invariant 5). The gap runs from the last entry.
    /// </summary>
    /// <param name="sessionId">The session that starts to record.</param>
    private async Task MarkInterruptionAsync(Guid sessionId)
    {
        HeartRateEntry? last = await _store.FindLastAsync(sessionId, _lifetime.Token).ConfigureAwait(false);
        if (last is null || last.Kind == HeartRateEntryKind.Stopped)
        {
            return;
        }

        HeartRateReceipt now = Now();
        await AppendEventAsync(HeartRateEntryKind.Interrupted, now).ConfigureAwait(false);
        _listener.OnInterrupted(Outage(last.Receipt, now));
    }

    /// <summary>
    /// Gives the monotonic time between two receipts, or null when the phone restarted between them. After a restart,
    /// the monotonic time starts again near zero, so it no longer moves with the UTC time.
    /// </summary>
    /// <param name="before">The earlier receipt.</param>
    /// <param name="after">The later receipt.</param>
    /// <returns>The outage, or null.</returns>
    private static TimeSpan? Outage(HeartRateReceipt before, HeartRateReceipt after)
    {
        TimeSpan elapsed = after.Elapsed - before.Elapsed;
        TimeSpan wall = after.Utc - before.Utc;
        return elapsed >= TimeSpan.Zero && (wall - elapsed).Duration() <= s_sameBootTolerance ? elapsed : null;
    }

    private async Task SelectCoreAsync(HeartRateSensor sensor)
    {
        await _store.SavePreferredAsync(sensor, _lifetime.Token).ConfigureAwait(false);
        if (_sessionId is null || string.Equals(_sensor?.Address, sensor.Address, StringComparison.Ordinal))
        {
            return;
        }

        await CloseAsync().ConfigureAwait(false);
        _sensor = sensor;
        await AppendEventAsync(HeartRateEntryKind.SourceChanged).ConfigureAwait(false);
        await ConnectWhenAvailableAsync(HeartRateStatus.Connecting).ConfigureAwait(false);
    }

    private async Task ForgetCoreAsync()
    {
        await _store.ForgetPreferredAsync(_lifetime.Token).ConfigureAwait(false);
        if (_sessionId is null || _sensor is null)
        {
            return;
        }

        await CloseAsync().ConfigureAwait(false);
        await AppendEventAsync(HeartRateEntryKind.Stopped).ConfigureAwait(false);
        _sensor = null;
        SetState(HeartRateStatus.NoSensor, beatsPerMinute: null);
    }

    private async Task EndCoreAsync(Guid sessionId)
    {
        if (_sessionId == sessionId)
        {
            await StopCoreAsync().ConfigureAwait(false);
            return;
        }

        HeartRateEntry? last;
        try
        {
            last = await _store.FindLastAsync(sessionId, _lifetime.Token).ConfigureAwait(false);
        }
        catch (WorkoutStoreException)
        {
            // The store logged the failure. The session ends, and its ledger stays as it is.
            return;
        }

        if (last is null || last.Kind == HeartRateEntryKind.Stopped)
        {
            return;
        }

        HeartRateReceipt now = Now();
        if (await TryAppendAsync(sessionId, HeartRateEntry.Event(HeartRateEntryKind.Interrupted, sensor: null, now)).ConfigureAwait(false))
        {
            _listener.OnInterrupted(Outage(last.Receipt, now));
            _ = await TryAppendAsync(sessionId, HeartRateEntry.Event(HeartRateEntryKind.Stopped, sensor: null, now)).ConfigureAwait(false);
        }
    }

    private async Task StopCoreAsync()
    {
        if (_sessionId is null)
        {
            return;
        }

        await CloseAsync().ConfigureAwait(false);
        await AppendEventAsync(HeartRateEntryKind.Stopped).ConfigureAwait(false);
        _listener.OnStopped(new HeartRateCounts(_valid, _invalid, _stored, _connectAttempts));
        _sessionId = null;
        _sensor = null;
        SetState(HeartRateStatus.Idle, beatsPerMinute: null);
    }

    private async Task TickCoreAsync()
    {
        if (_sessionId is null || _sensor is null)
        {
            return;
        }

        TimeSpan now = Now().Elapsed;
        HeartRateStatus status = _state.Status;
        if (_connection is not null)
        {
            // A phone can drop the link with no disconnect callback, for example when Bluetooth turns off. A change of
            // the availability or a long silence then ends the link, so that the capture can connect again.
            if (_source.Availability != HeartRateAvailability.Available || now - _lastSample >= s_silentLinkAfter)
            {
                await LinkLostAsync(now).ConfigureAwait(false);
            }
            else if (status is HeartRateStatus.Connected or HeartRateStatus.Live or HeartRateStatus.NoContact
                && now - _lastSample >= s_staleAfter)
            {
                await AppendEventAsync(HeartRateEntryKind.Stale).ConfigureAwait(false);
                SetState(HeartRateStatus.Stale, beatsPerMinute: null);
            }

            return;
        }

        if (status is HeartRateStatus.PermissionDenied or HeartRateStatus.BluetoothOff)
        {
            await ConnectWhenAvailableAsync(HeartRateStatus.Connecting).ConfigureAwait(false);
        }
        else if (!_attemptPending && now - _lastAttemptStart >= s_retryAfter)
        {
            await ConnectWhenAvailableAsync(status).ConfigureAwait(false);
        }
    }

    /// <summary>Starts a connect attempt, or writes and shows why the phone cannot use a sensor now.</summary>
    /// <param name="status">The status while the attempt runs: connecting or reconnecting.</param>
    private async Task ConnectWhenAvailableAsync(HeartRateStatus status)
    {
        HeartRateStatus? unavailable = _source.Availability switch
        {
            HeartRateAvailability.PermissionDenied => HeartRateStatus.PermissionDenied,
            HeartRateAvailability.BluetoothOff => HeartRateStatus.BluetoothOff,
            HeartRateAvailability.Available => null,
            _ => null,
        };
        if (unavailable is { } reason)
        {
            // No attempt can start now, so the next attempt is not a timed reconnect.
            _linkLost = null;
            if (_state.Status != reason)
            {
                await AppendEventAsync(reason == HeartRateStatus.PermissionDenied ? HeartRateEntryKind.PermissionDenied : HeartRateEntryKind.BluetoothOff).ConfigureAwait(false);
                SetState(reason, beatsPerMinute: null);
            }

            return;
        }

        SetState(status, beatsPerMinute: null);
        StartAttempt(_sensor!);
    }

    private void StartAttempt(HeartRateSensor sensor)
    {
        int attempt = ++_attempt;
        _attemptPending = true;
        _lastAttemptStart = Now().Elapsed;
        _connectAttempts++;
        if (_linkLost is { } lost)
        {
            _linkLost = null;
            _listener.OnReconnectAttempt(_lastAttemptStart - lost);
        }

        Task<IAsyncDisposable?> connecting = _source.ConnectAsync(sensor, new AttemptObserver(this, attempt), _lifetime.Token);
        _ = ForwardAttemptAsync(attempt, connecting);
    }

    /// <summary>Puts the result of a connect attempt in the queue. A fault or a cancellation is a failed attempt.</summary>
    /// <param name="attempt">The attempt.</param>
    /// <param name="connecting">The attempt task of the source.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The source must not throw. If it does, the attempt failed and the capture tries again.")]
    private async Task ForwardAttemptAsync(int attempt, Task<IAsyncDisposable?> connecting)
    {
        IAsyncDisposable? connection = null;
        Exception? fault = null;
        try
        {
            connection = await connecting.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            fault = exception;
        }

        bool queued = Post(() =>
        {
            if (fault is not null)
            {
                _listener.OnFault(fault);
            }

            return CompleteAttemptAsync(attempt, connection);
        });
        if (!queued && connection is not null)
        {
            // The capture is disposed, so nothing else closes the connection.
            await CloseQuietlyAsync(connection).ConfigureAwait(false);
        }
    }

    private async Task CompleteAttemptAsync(int attempt, IAsyncDisposable? connection)
    {
        if (attempt != _attempt || _sessionId is null)
        {
            if (connection is not null)
            {
                await CloseQuietlyAsync(connection).ConfigureAwait(false);
            }

            return;
        }

        _attemptPending = false;
        if (connection is null)
        {
            _early.Clear();
            _listener.OnConnectAttempt(HeartRateConnectOutcome.Failed);
            return;
        }

        _listener.OnConnectAttempt(HeartRateConnectOutcome.Connected);
        _connection = connection;
        HeartRateReceipt now = Now();
        _lastSample = now.Elapsed;

        // The sensor was connected before it sent a notification. The connected event then has the time of the
        // first early notification, so the ledger time never goes back.
        HeartRateReceipt connectedAt = _early.Count > 0 && _early[0].Receipt.Elapsed < now.Elapsed ? _early[0].Receipt : now;
        await AppendEventAsync(HeartRateEntryKind.Connected, connectedAt).ConfigureAwait(false);
        SetState(HeartRateStatus.Connected, beatsPerMinute: null);
        (byte[] Payload, HeartRateReceipt Receipt)[] early = [.. _early];
        _early.Clear();
        foreach ((byte[] payload, HeartRateReceipt receipt) in early)
        {
            await ReceiveAsync(attempt, payload, receipt).ConfigureAwait(false);
        }
    }

    private async Task ReceiveAsync(int attempt, byte[] payload, HeartRateReceipt receipt)
    {
        if (attempt == _attempt && _attemptPending)
        {
            // The source can send a notification before the result of the connect reaches the queue. Keep it, so the
            // ledger has it after the connected event. A failed attempt drops it.
            _early.Add((payload, receipt));
            return;
        }

        if (attempt != _attempt || _connection is null || _sessionId is not { } sessionId)
        {
            return;
        }

        if (!HeartRateMeasurement.TryParse(payload, out HeartRateMeasurement? measurement))
        {
            _invalid++;
            return;
        }

        _valid++;
        _lastSample = receipt.Elapsed;
        Volatile.Write(ref _liveSampleTicks, receipt.Elapsed.Ticks);
        if (await TryAppendAsync(sessionId, HeartRateEntry.Sample(_sensor!, measurement.BeatsPerMinute, measurement.SensorContact, receipt)).ConfigureAwait(false))
        {
            _stored++;
        }

        bool shown = measurement.SensorContact != SensorContact.NotDetected && HeartRateBpm.TryFromBeatsPerMinute(measurement.BeatsPerMinute, out _);
        SetState(shown ? HeartRateStatus.Live : HeartRateStatus.NoContact, shown ? measurement.BeatsPerMinute : null);
    }

    private async Task DisconnectedAsync(int attempt, TimeSpan detected)
    {
        if (attempt != _attempt || _connection is null)
        {
            return;
        }

        await LinkLostAsync(detected).ConfigureAwait(false);
    }

    /// <summary>
    /// Closes the lost link and writes the gap. Then the capture reconnects at once, or writes and shows why the phone
    /// cannot use a sensor now.
    /// </summary>
    /// <param name="detected">The monotonic time at which the app learned of the lost link: the disconnect callback, or the tick that found it.</param>
    private async Task LinkLostAsync(TimeSpan detected)
    {
        _linkLost = detected;
        await CloseAsync().ConfigureAwait(false);
        await AppendEventAsync(HeartRateEntryKind.Disconnected).ConfigureAwait(false);
        if (_source.Availability == HeartRateAvailability.Available)
        {
            await AppendEventAsync(HeartRateEntryKind.Reconnecting).ConfigureAwait(false);
        }

        await ConnectWhenAvailableAsync(HeartRateStatus.Reconnecting).ConfigureAwait(false);
    }

    /// <summary>Closes the active connection and makes each pending attempt and each late notification void.</summary>
    private async Task CloseAsync()
    {
        _attempt++;
        _attemptPending = false;
        _early.Clear();
        IAsyncDisposable? connection = _connection;
        _connection = null;
        if (connection is not null)
        {
            await CloseQuietlyAsync(connection).ConfigureAwait(false);
        }
    }

    /// <summary>Closes a connection. A failed close goes to the listener: the capture has already left the link.</summary>
    /// <param name="connection">The connection.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A platform close can throw anything. A stop or a reconnect must still complete.")]
    private async Task CloseQuietlyAsync(IAsyncDisposable connection)
    {
        try
        {
            await connection.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _listener.OnFault(exception);
        }
    }

    private Task AppendEventAsync(HeartRateEntryKind kind)
    {
        return AppendEventAsync(kind, Now());
    }

    private async Task AppendEventAsync(HeartRateEntryKind kind, HeartRateReceipt receipt)
    {
        if (_sessionId is { } sessionId)
        {
            _ = await TryAppendAsync(sessionId, HeartRateEntry.Event(kind, _sensor, receipt)).ConfigureAwait(false);
        }
    }

    private async Task<bool> TryAppendAsync(Guid sessionId, HeartRateEntry entry)
    {
        try
        {
            await _store.AppendAsync(sessionId, entry, _lifetime.Token).ConfigureAwait(false);
            _storeFailing = false;
            return true;
        }
        catch (WorkoutStoreException exception)
        {
            if (!_storeFailing)
            {
                _storeFailing = true;
                _listener.OnStoreFailed(exception);
            }

            return false;
        }
    }

    private void SetState(HeartRateStatus status, int? beatsPerMinute)
    {
        HeartRateCaptureState previous = _state;
        HeartRateCaptureState next = new(status, _sensor, beatsPerMinute);
        if (next == previous)
        {
            return;
        }

        Volatile.Write(ref _state, next);
        if (previous.Status != status)
        {
            _listener.OnStatusChanged(previous.Status, status);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private HeartRateReceipt Now()
    {
        return new HeartRateReceipt(_clock.GetUtcNow(), _clock.GetElapsedTime(0, _clock.GetTimestamp()));
    }

    /// <summary>Puts the notifications of one connect attempt in the queue, with the receipt time of each one.</summary>
    /// <param name="capture">The capture.</param>
    /// <param name="attempt">The attempt.</param>
    private sealed class AttemptObserver(HeartRateCapture capture, int attempt) : IHeartRateObserver
    {
        public void OnMeasurement(ReadOnlySpan<byte> payload)
        {
            HeartRateReceipt receipt = capture.Now();
            byte[] copy = payload.ToArray();
            _ = capture.Post(() => capture.ReceiveAsync(attempt, copy, receipt));
        }

        public void OnDisconnected()
        {
            TimeSpan detected = capture.Now().Elapsed;
            _ = capture.Post(() => capture.DisconnectedAsync(attempt, detected));
        }
    }
}
