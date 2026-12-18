using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Core.Recording;

/// <summary>
/// The recording of the open session (R16). The UI and the Android recording service share one instance
/// per process. It keeps the heart rate capture and the workout notification in step with the open session: after
/// each committed session change it reads the open session again, so a change from either surface shows on both.
/// Finish and discard stop the capture first, so the heart rate ledger ends inside the workout. While the open session
/// is active, the screen stays on; a pause, a finish or a discard lets it turn off.
/// </summary>
public sealed class WorkoutRecording : IDisposable
{
    private readonly WorkoutSessionCommands _sessions;
    private readonly HeartRateCapture _capture;
    private readonly IWorkoutNotificationController _notifications;
    private readonly IScreenWake _screen;
    private readonly Lock _gate = new();
    private Task _tail = Task.CompletedTask;
    private bool _shown;
    private bool _screenOn;

    /// <summary>Creates the recording. It records nothing until a session changes or <see cref="SyncAsync"/> runs.</summary>
    /// <param name="sessions">The session commands of the process.</param>
    /// <param name="capture">The heart rate capture of the process.</param>
    /// <param name="notifications">The workout notification of the platform.</param>
    /// <param name="screen">Keeps the screen on while the open session is active.</param>
    public WorkoutRecording(WorkoutSessionCommands sessions, HeartRateCapture capture, IWorkoutNotificationController notifications, IScreenWake screen)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _capture = capture ?? throw new ArgumentNullException(nameof(capture));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
        _screen = screen ?? throw new ArgumentNullException(nameof(screen));
        _sessions.Changed += OnSessionChanged;
    }

    /// <summary>Gets the session that records, or null when none records.</summary>
    public Guid? SessionId
    {
        get
        {
            lock (_gate)
            {
                return field;
            }
        }

        private set
        {
            lock (_gate)
            {
                field = value;
            }
        }
    }

    /// <summary>
    /// Gets the open session as the last sync read it, or null when none is open. A host reads it to follow the rest of the
    /// workout without the screen. It is a snapshot: the object does not change, and a later sync replaces it.
    /// </summary>
    public WorkoutSession? OpenSession
    {
        get
        {
            lock (_gate)
            {
                return field;
            }
        }

        private set
        {
            lock (_gate)
            {
                field = value;
            }
        }
    }

    /// <summary>Gets a value indicating whether the user blocked the workout notification.</summary>
    public bool IsNotificationBlocked => _notifications.IsBlocked;

    /// <summary>
    /// Records the open session, or stops when no session is open. A session that records already goes on. The first
    /// start after the process ended writes an interruption in the heart rate ledger.
    /// </summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the capture and the notification follow the open session.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read the open session.</exception>
    public Task SyncAsync(CancellationToken cancellationToken)
    {
        return Enqueue(SyncCoreAsync).WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Syncs again after the work before it, and returns at once, but only while a session records. An unfinished
    /// workout that the user did not resume stays as it is (R14). A store failure leaves the state as it is. The
    /// platform calls it after a permission change, for example a Bluetooth grant that lets the recording service start.
    /// </summary>
    public void SyncLater()
    {
        _ = Enqueue(() => SessionId is null ? Task.CompletedTask : SyncQuietlyAsync());
    }

    /// <summary>
    /// Completes a session. The capture stops first, or ends the ledger of a session that does not record. When the
    /// session does not complete, the open session records again. Only the UI calls it, after the user confirmed
    /// (R16).
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The result of the complete command.</returns>
    public Task<SessionCommandResult> FinishAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return EndAsync(sessionId, () => _sessions.CompleteAsync(sessionId, CancellationToken.None), cancellationToken);
    }

    /// <summary>
    /// Discards a session. The capture stops first, or ends the ledger of a session that does not record. When the
    /// session is not discarded, the open session records again.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The result of the discard command.</returns>
    public Task<SessionCommandResult> DiscardAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return EndAsync(sessionId, () => _sessions.DiscardAsync(sessionId, CancellationToken.None), cancellationToken);
    }

    /// <summary>
    /// Pauses the session that records, for the Pause action of the workout notification (R16). It runs after each
    /// change before it, so an action that comes during a finish or a discard changes nothing.
    /// </summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the command ran. A store failure is in the store log.</returns>
    public Task PauseFromNotificationAsync(CancellationToken cancellationToken)
    {
        return Enqueue(() => SessionId is { } id ? _sessions.PauseAsync(id, CancellationToken.None) : Task.CompletedTask).WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Resumes the session that records, for the Resume action of the workout notification (R16). It runs after
    /// each change before it, so an action that comes during a finish or a discard changes nothing.
    /// </summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the command ran. A store failure is in the store log.</returns>
    public Task ResumeFromNotificationAsync(CancellationToken cancellationToken)
    {
        return Enqueue(() => SessionId is { } id ? _sessions.ResumeAsync(id, CancellationToken.None) : Task.CompletedTask).WaitAsync(cancellationToken);
    }

    /// <summary>Waits until the recording handled each change that it received before.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the recording reached this point.</returns>
    public Task WhenIdleAsync(CancellationToken cancellationToken)
    {
        return Enqueue(static () => Task.CompletedTask).WaitAsync(cancellationToken);
    }

    /// <summary>Stops following the session changes. It does not stop the capture: the process owns it.</summary>
    public void Dispose()
    {
        _sessions.Changed -= OnSessionChanged;
    }

    private Task<SessionCommandResult> EndAsync(Guid sessionId, Func<Task<SessionCommandResult>> command, CancellationToken cancellationToken)
    {
        Task<SessionCommandResult> work = Enqueue(async () =>
        {
            await _capture.EndAsync(sessionId, CancellationToken.None).ConfigureAwait(false);
            SessionId = null;
            SessionCommandResult result = await command().ConfigureAwait(false);
            await SyncQuietlyAsync().ConfigureAwait(false);
            return result;
        });
        return work.WaitAsync(cancellationToken);
    }

    private void OnSessionChanged(object? sender, SessionChangedEventArgs e)
    {
        _ = Enqueue(SyncQuietlyAsync);
    }

    /// <summary>Syncs, and leaves the state as it is when the store cannot read. The next change syncs again.</summary>
    /// <returns>A task that never faults for a store failure.</returns>
    private async Task SyncQuietlyAsync()
    {
        try
        {
            await SyncCoreAsync().ConfigureAwait(false);
        }
        catch (WorkoutStoreException)
        {
            // The store reported the failure. The capture and the notification keep their state.
        }
    }

    private async Task SyncCoreAsync()
    {
        WorkoutSession? open = await _sessions.FindOpenAsync(CancellationToken.None).ConfigureAwait(false);
        if (open is null)
        {
            OpenSession = null;
            if (SessionId is not null)
            {
                await _capture.StopAsync(CancellationToken.None).ConfigureAwait(false);
                SessionId = null;
            }

            if (_shown)
            {
                _shown = false;
                _notifications.Hide();
            }

            KeepScreenOn(keepOn: false);
            return;
        }

        if (SessionId != open.Id)
        {
            try
            {
                await _capture.StartAsync(open.Id, CancellationToken.None).ConfigureAwait(false);
            }
            catch (WorkoutStoreException)
            {
                // The capture shows no sensor. The workout records without heart rate.
            }

            SessionId = open.Id;
        }

        OpenSession = open;
        _shown = true;
        _notifications.Show(open);
        KeepScreenOn(open.State == WorkoutSessionState.Active);
    }

    /// <summary>Tells the platform only about a change, so a set or a rest does not touch the window.</summary>
    /// <param name="keepOn">True while the open session is active.</param>
    private void KeepScreenOn(bool keepOn)
    {
        if (_screenOn == keepOn)
        {
            return;
        }

        _screenOn = keepOn;
        _screen.KeepOn(keepOn);
    }

    private Task<bool> Enqueue(Func<Task> work)
    {
        return Enqueue(async () =>
        {
            await work().ConfigureAwait(false);
            return true;
        });
    }

    /// <summary>Runs work after the work before it, one at a time, in the order of the calls.</summary>
    /// <typeparam name="TResult">The result type.</typeparam>
    /// <param name="work">The work.</param>
    /// <returns>The task of the work.</returns>
    private Task<TResult> Enqueue<TResult>(Func<Task<TResult>> work)
    {
        lock (_gate)
        {
            Task<TResult> next = RunAfterAsync(_tail, work);
            _tail = next;
            return next;
        }
    }

    private static async Task<TResult> RunAfterAsync<TResult>(Task before, Func<Task<TResult>> work)
    {
        await before.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return await work().ConfigureAwait(false);
    }
}
