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
    private TimeSpan _lastSample;
    private int _valid;
    private int _invalid;
    private int _stored;
    private int _connectAttempts;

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

    /// <summary>Gets the state for the UI.</summary>
    public HeartRateCaptureState State { get; private set; } = HeartRateCaptureState.Idle;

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
    public Task TickAsync(CancellationToken cancellationToken)
    {
        return EnqueueAsync(TickCoreAsync, cancellationToken);
    }

    /// <summary>Waits until the capture handled each notification and each request that it received before.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the queue reached this point.</returns>
    public Task WhenIdleAsync(CancellationToken cancellationToken)
    {
        return EnqueueAsync(static () => Task.CompletedTask, cancellationToken);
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
            await work().ConfigureAwait(false);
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
        _sensor = await _store.FindPreferredAsync(_lifetime.Token).ConfigureAwait(false);
        if (_sensor is null)
        {
            SetState(HeartRateStatus.NoSensor, beatsPerMinute: null);
            return;
        }

        await ConnectWhenAvailableAsync(HeartRateStatus.Connecting).ConfigureAwait(false);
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
        HeartRateStatus status = State.Status;
        if (_connection is not null)
        {
            // A phone can drop the link with no disconnect callback, for example when Bluetooth turns off. A change of
            // the availability or a long silence then ends the link, so that the capture can connect again.
            if (_source.Availability != HeartRateAvailability.Available || now - _lastSample >= s_silentLinkAfter)
            {
                await LinkLostAsync().ConfigureAwait(false);
            }
            else if (status is HeartRateStatus.Connected or HeartRateStatus.Live or HeartRateStatus.NoContact && now - _lastSample >= s_staleAfter)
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
            if (State.Status != reason)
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
        IAsyncDisposable? connection;
        try
        {
            connection = await connecting.ConfigureAwait(false);
        }
        catch (Exception)
        {
            connection = null;
        }

        _ = Post(() => CompleteAttemptAsync(attempt, connection));
    }

    private async Task CompleteAttemptAsync(int attempt, IAsyncDisposable? connection)
    {
        if (attempt != _attempt || _sessionId is null)
        {
            if (connection is not null)
            {
                await connection.DisposeAsync().ConfigureAwait(false);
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
        _lastSample = Now().Elapsed;
        await AppendEventAsync(HeartRateEntryKind.Connected).ConfigureAwait(false);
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
        if (await TryAppendAsync(sessionId, HeartRateEntry.Sample(_sensor!, measurement.BeatsPerMinute, measurement.SensorContact, receipt)).ConfigureAwait(false))
        {
            _stored++;
        }

        bool shown = measurement.SensorContact != SensorContact.NotDetected && HeartRateBpm.TryFromBeatsPerMinute(measurement.BeatsPerMinute, out _);
        SetState(shown ? HeartRateStatus.Live : HeartRateStatus.NoContact, shown ? measurement.BeatsPerMinute : null);
    }

    private async Task DisconnectedAsync(int attempt)
    {
        if (attempt != _attempt || _connection is null)
        {
            return;
        }

        await LinkLostAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Closes the lost link and writes the gap. Then the capture reconnects at once, or writes and shows why the phone
    /// cannot use a sensor now.
    /// </summary>
    private async Task LinkLostAsync()
    {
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
            await connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task AppendEventAsync(HeartRateEntryKind kind)
    {
        if (_sessionId is { } sessionId)
        {
            _ = await TryAppendAsync(sessionId, HeartRateEntry.Event(kind, _sensor, Now())).ConfigureAwait(false);
        }
    }

    private async Task<bool> TryAppendAsync(Guid sessionId, HeartRateEntry entry)
    {
        try
        {
            await _store.AppendAsync(sessionId, entry, _lifetime.Token).ConfigureAwait(false);
            return true;
        }
        catch (WorkoutStoreException exception)
        {
            _listener.OnStoreFailed(exception);
            return false;
        }
    }

    private void SetState(HeartRateStatus status, int? beatsPerMinute)
    {
        HeartRateCaptureState previous = State;
        HeartRateCaptureState next = new(status, _sensor, beatsPerMinute);
        if (next == previous)
        {
            return;
        }

        State = next;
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
            _ = capture.Post(() => capture.DisconnectedAsync(attempt));
        }
    }
}
