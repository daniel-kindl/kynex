using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.HealthSync;

/// <summary>
/// The ownership-aware Health Connect sync (R-030 to R-033, HC-001). It writes each completed Kynex workout and its heart
/// rate with stable keys and the workout revision as version, and it deletes the records of a deleted workout. It runs in
/// the background, apart from the local commands: a local command never waits for it, and a sync failure never changes a
/// local result (invariant 7). The persisted queue keeps each change that Health Connect does not have yet.
/// </summary>
public sealed class HealthConnectSync : IDisposable
{
    /// <summary>The shortest wait of the retry timer, so a due time in the past never starts runs one after the other.</summary>
    private static readonly TimeSpan s_shortestWait = TimeSpan.FromSeconds(1);

    private readonly IHealthRecordSync _platform;
    private readonly IHealthSyncStore _store;
    private readonly TimeProvider _clock;
    private readonly IHealthSyncListener _listener;
    private readonly HealthExporter _exporter;
    private readonly HealthImporter _importer;
    private readonly SemaphoreSlim _runGate = new(1, 1);
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _stop = new();
    private HealthSyncStatus _status = HealthSyncStatus.Checking;
    private HealthAccess? _reportedAccess;
    private WorkoutSessionCommands? _commands;
    private ITimer? _timer;
    private Task _loop = Task.CompletedTask;
    private bool _looping;
    private bool _again;
    private bool _force;
    private bool _disposed;
    private int _failedRuns;

    /// <summary>Creates the sync.</summary>
    /// <param name="platform">The Health Connect port.</param>
    /// <param name="store">The durable sync state.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="listener">Receives the diagnostic events.</param>
    public HealthConnectSync(IHealthRecordSync platform, IHealthSyncStore store, TimeProvider clock, IHealthSyncListener listener)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(listener);
        _platform = platform;
        _store = store;
        _clock = clock;
        _listener = listener;
        _exporter = new HealthExporter(platform, store, clock, listener);
        _importer = new HealthImporter(platform, store, clock, listener);
    }

    /// <summary>Occurs when the status changes, on the thread of the sync. A handler must not throw.</summary>
    public event EventHandler? StatusChanged;

    /// <summary>Gets the status after the last run.</summary>
    public HealthSyncStatus Status => Volatile.Read(ref _status);

    /// <summary>
    /// Starts a sync after each committed change of a completed workout: a completion, a correction or a deletion. The
    /// handler only asks for a run, so the command does not wait for the sync.
    /// </summary>
    /// <param name="commands">The workout session commands.</param>
    public void Watch(WorkoutSessionCommands commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        lock (_gate)
        {
            _commands?.Changed -= OnSessionChanged;
            _commands = commands;
            commands.Changed += OnSessionChanged;
        }
    }

    /// <summary>
    /// Asks for a sync in the background and returns at once. A request during a run starts one more run after it. A
    /// failed run goes to the listener, never to the caller.
    /// </summary>
    public void RequestSync()
    {
        Request(force: false);
    }

    /// <summary>Asks for a sync that also tries each change that waits for its next attempt or that Health Connect refused.</summary>
    public void RetryNow()
    {
        Request(force: true);
    }

    /// <summary>Waits until the runs that <see cref="RequestSync"/> started have ended.</summary>
    /// <returns>A task that completes when no run is in progress.</returns>
    public Task WhenIdleAsync()
    {
        lock (_gate)
        {
            return _loop;
        }
    }

    /// <summary>Runs one sync now. Only one run runs at a time.</summary>
    /// <param name="force">True to also try each change that waits for its next attempt or that Health Connect refused.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The status after the run.</returns>
    public async Task<HealthSyncStatus> RunAsync(bool force, CancellationToken cancellationToken)
    {
        await _runGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            SetStatus(Status with { IsRunning = true });
            HealthExportRun run = new();
            HealthSyncStatus status = await RunCoreAsync(run, force, cancellationToken).ConfigureAwait(false);
            SetStatus(status);
            _listener.OnRunFinished(status, new HealthRunCounts(run.Exported, run.Deleted, run.Import?.Imported ?? 0, run.Import?.Removed ?? 0));
            return status;
        }
        finally
        {
            _ = _runGate.Release();
        }
    }

    /// <summary>Stops the background runs and the retry timer.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _commands?.Changed -= OnSessionChanged;
            _timer?.Dispose();
        }

        _stop.Cancel();
        _stop.Dispose();
        _runGate.Dispose();
    }

    private void OnSessionChanged(object? sender, SessionChangedEventArgs e)
    {
        if (e.Session.State == WorkoutSessionState.Completed)
        {
            RequestSync();
        }
    }

    private void Request(bool force)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _again = true;
            _force |= force;
            if (_looping)
            {
                return;
            }

            _looping = true;
            _loop = Task.Run(LoopAsync, CancellationToken.None);
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A sync fault must never reach a local command or the UI. The listener reports it, and the next trigger runs again.")]
    private async Task LoopAsync()
    {
        while (true)
        {
            bool force;
            CancellationToken stop;
            lock (_gate)
            {
                if (!_again || _disposed)
                {
                    _looping = false;
                    ScheduleRetry();
                    return;
                }

                _again = false;
                force = _force;
                _force = false;
                stop = _stop.Token;
            }

            try
            {
                _ = await RunAsync(force, stop).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _listener.OnFault(exception);
                SetStatus(WaitAfterFailure(Status));
            }
        }
    }

    /// <summary>Starts a timer for the next attempt of a change that failed. Call it under the lock.</summary>
    private void ScheduleRetry()
    {
        _timer?.Dispose();
        _timer = null;
        if (Status.NextAttemptAt is { } at)
        {
            TimeSpan due = at - _clock.GetUtcNow();
            _timer = _clock.CreateTimer(static state => ((HealthConnectSync)state!).RequestSync(), this, due > s_shortestWait ? due : s_shortestWait, Timeout.InfiniteTimeSpan);
        }
    }

    private void SetStatus(HealthSyncStatus status)
    {
        Volatile.Write(ref _status, status);
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ReportAccess(HealthAccess access)
    {
        if (access != _reportedAccess)
        {
            _reportedAccess = access;
            _listener.OnAccessChanged(access);
        }
    }

    private async Task<HealthSyncStatus> RunCoreAsync(HealthExportRun run, bool force, CancellationToken cancellationToken)
    {
        HealthAccess access = await _platform.GetAccessAsync(cancellationToken).ConfigureAwait(false);
        ReportAccess(access);
        if (!access.IsAvailable)
        {
            return HealthExportRun.Status(HealthExportState.Unavailable, HealthPermissions.None, []);
        }

        try
        {
            HealthExportSnapshot snapshot = await _store.ReadExportAsync(cancellationToken).ConfigureAwait(false);
            if (access.Granted == HealthPermissions.None && snapshot.ConnectedAt is null)
            {
                return HealthExportRun.Status(HealthExportState.Off, access.Granted, []);
            }

            if (snapshot.ConnectedAt is null)
            {
                await _store.MarkConnectedAsync(_clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
            }

            run.Start(snapshot);
            if (!HealthExportPlan.SameEntries(run.Queue, snapshot.Queue))
            {
                await _store.SaveQueueAsync(run.Queue, cancellationToken).ConfigureAwait(false);
            }

            run.Blocked = !access.Granted.HasFlag(HealthPermissions.Export);
            if (!run.Blocked)
            {
                await _exporter.ExportAsync(run, force, cancellationToken).ConfigureAwait(false);
            }

            run.Import = await _importer.ImportAsync(access.Granted, run.Mappings.Keys.ToHashSet(), force, cancellationToken).ConfigureAwait(false);
        }
        catch (WorkoutStoreException exception)
        {
            _listener.OnStoreFailed(exception);
            return StoreFailed(run, access.Granted);
        }

        _failedRuns = 0;
        HealthSyncStatus status = run.Status(access.Granted);
        return run.Import?.Apply(status) ?? status with { Import = Status.Import, HistoryLimited = Status.HistoryLimited };
    }

    /// <summary>Gives the status after a store failure, with the next attempt time of a failed run.</summary>
    /// <param name="run">The run that failed.</param>
    /// <param name="granted">The granted permissions.</param>
    /// <returns>The status.</returns>
    private HealthSyncStatus StoreFailed(HealthExportRun run, HealthPermissions granted)
    {
        HealthSyncStatus status = run.Started ? run.Status(granted) with { Import = Status.Import, HistoryLimited = Status.HistoryLimited } : Status;
        return WaitAfterFailure(status);
    }

    /// <summary>
    /// Gives the status after a run that failed with a store failure or a fault. The next attempt waits 30 seconds after
    /// the failure, and twice as long after each next failed run, up to 1 hour. A run that succeeds starts the count again.
    /// An attempt time of an earlier run never applies, because it can be in the past.
    /// </summary>
    /// <param name="status">The status to change.</param>
    /// <returns>The status with no run in progress and the next attempt time.</returns>
    private HealthSyncStatus WaitAfterFailure(HealthSyncStatus status)
    {
        _failedRuns++;
        return status with { IsRunning = false, NextAttemptAt = _clock.GetUtcNow() + HealthRetry.Delay(_failedRuns) };
    }
}
