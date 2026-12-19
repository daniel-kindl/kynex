using System;
using System.Threading;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Kynex.App;
using Kynex.Core.Training;

namespace Kynex.Android.Platform;

/// <summary>
/// The foreground service that keeps the process, the Bluetooth link, the timers and so the recording alive while the screen
/// is off (R16, C-001). Its type is specialUse, for the timers, and connectedDevice too while a Bluetooth permission is
/// granted, for the sensor. It shows the workout notification with Pause or Resume and Finish. Pause and
/// Resume run the session commands that the UI uses. Finish opens the app at the finish question, so a finish always
/// needs a confirmation (R16). The recording follows the open session: <see cref="RecordingNotification"/> starts
/// and stops this service. The service does not restart on its own after the process ended. The next launch offers
/// recovery (R14).
/// </summary>
[Service(Name = "dev.danielkindl.kynex.RecordingService", Exported = false, ForegroundServiceType = ForegroundService.TypeConnectedDevice | ForegroundService.TypeSpecialUse)]
[Property("android.app.PROPERTY_SPECIAL_USE_FGS_SUBTYPE", Value = "workout timer and rest countdown")]
public sealed class RecordingService : Service
{
    /// <summary>The action that shows the notification for the open session, or changes it.</summary>
    internal const string ACTION_SHOW = "dev.danielkindl.kynex.action.SHOW";

    private const string ACTION_PAUSE = "dev.danielkindl.kynex.action.PAUSE";
    private const string ACTION_RESUME = "dev.danielkindl.kynex.action.RESUME";
    private const string ACTION_STOP_SET = "dev.danielkindl.kynex.action.STOP_SET";
    private const string ACTION_CANCEL_SET = "dev.danielkindl.kynex.action.CANCEL_SET";
    private const string EXTRA_RUN = "dev.danielkindl.kynex.extra.RUN";
    private const string CHANNEL_ID = "workout";
    private const int NOTIFICATION_ID = 2001;
    private const int PAUSE_REQUEST = 1;
    private const int RESUME_REQUEST = 2;
    private const int STOP_SET_REQUEST_BASE = 1000;
    private const int CANCEL_SET_REQUEST_BASE = 2000;

    private static readonly TimeSpan s_countsEvery = TimeSpan.FromMinutes(1);
    private static RecordingService? s_running;
    private static WorkoutSession? s_session;

    private readonly Lock _gate = new();
    private readonly Handler _main = new(Looper.MainLooper!);
    private Timer? _countsTimer;
    private TimerTicker? _ticker;
    private TimerPulse? _pulse;
    private WorkoutSessionState? _shownState;
    private bool _expectedStop;
    private bool _refused;
    private ForegroundService _foregroundTypes;

    /// <summary>Gets the service while it runs in the foreground, or null.</summary>
    internal static RecordingService? Running => Volatile.Read(ref s_running);

    /// <summary>
    /// Sets the open session that the notification shows. The next start or update of the service reads it.
    /// </summary>
    /// <param name="session">The open session.</param>
    internal static void SetSession(WorkoutSession session)
    {
        _ = Interlocked.Exchange(ref s_session, session);
    }

    /// <summary>
    /// Clears the open session because it ended. A service that Android starts after this, for a show that came
    /// before the end, goes to the foreground for a moment, as Android requires, and then stops.
    /// </summary>
    internal static void ClearSession()
    {
        _ = Interlocked.Exchange(ref s_session, value: null);
    }

    /// <summary>The service does not support binding.</summary>
    /// <param name="intent">The bind intent.</param>
    /// <returns>Always null.</returns>
    public override IBinder? OnBind(Intent? intent)
    {
        return null;
    }

    /// <summary>Shows the notification in the foreground, or runs Pause or Resume from the notification.</summary>
    /// <param name="intent">The start intent.</param>
    /// <param name="flags">The start flags.</param>
    /// <param name="startId">The start ID.</param>
    /// <returns>Always <see cref="StartCommandResult.NotSticky"/>: the next launch offers recovery.</returns>
    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        string? action = intent?.Action;
        if (action is not null && (string.Equals(action, ACTION_PAUSE, StringComparison.Ordinal) || string.Equals(action, ACTION_RESUME, StringComparison.Ordinal) || string.Equals(action, ACTION_STOP_SET, StringComparison.Ordinal) || string.Equals(action, ACTION_CANCEL_SET, StringComparison.Ordinal)))
        {
            RunNotificationAction(action, intent?.GetStringExtra(EXTRA_RUN));
        }
        else if (Running is null)
        {
            StartInForeground();
        }
        else
        {
            Refresh();
        }

        return StartCommandResult.NotSticky;
    }

    /// <summary>
    /// Changes the notification to the open session and the timer that counts, and starts or stops the ticks of the timers. It
    /// runs on the main looper, where the timers live, also when a thread of the recording asks for it.
    /// </summary>
    internal void Refresh()
    {
        _ = _main.Post(RefreshOnMain);
    }

    private void RefreshOnMain()
    {
        // A refresh that was queued before the service ended must not bring it back: it has no notification to change and no ticks to start.
        if (!ReferenceEquals(Running, this) || Volatile.Read(ref s_session) is not { } session)
        {
            return;
        }

        _pulse?.Tick();

        bool changed;
        lock (_gate)
        {
            changed = _shownState != session.State;
            _shownState = session.State;
        }

        if (changed)
        {
            AppHost.RecordingLog.OnServiceStateChanged(session.State, AppHost.Elapsed);
        }

        TimerStatus timer = _pulse?.Status ?? TimerStatus.None;
        using Notification notification = RecordingNotificationBuilder.Build(this, CHANNEL_ID, session, PendingFor(ACTION_PAUSE, PAUSE_REQUEST), PendingFor(ACTION_RESUME, RESUME_REQUEST), timer, timer.CanStop ? PendingForRun(timer.Kind == TimerKind.LeadIn ? ACTION_CANCEL_SET : ACTION_STOP_SET, timer.RunId) : null);
        ForegroundService types = ForegroundTypes(this);
        if (types == _foregroundTypes)
        {
            Manager().Notify(NOTIFICATION_ID, notification);
        }
        else
        {
            // A Bluetooth permission came since the start, so the service takes the connectedDevice type too.
            RestartForeground(notification, types);
        }

        _ticker?.Arm();
    }

    /// <summary>
    /// Stops the service because the session ended. The service is no longer the running service, so a show for a new
    /// session starts a new service and does not change this one.
    /// </summary>
    internal void StopForSessionEnd()
    {
        _ = Interlocked.CompareExchange(ref s_running, value: null, comparand: this);
        lock (_gate)
        {
            _expectedStop = true;
        }

        StopSelf();
    }

    /// <summary>Removes the notification and logs whether the end of the session asked for the stop.</summary>
    public override void OnDestroy()
    {
        _ = Interlocked.CompareExchange(ref s_running, value: null, comparand: this);
        _main.RemoveCallbacksAndMessages(token: null);
        _countsTimer?.Dispose();
        StopTimers();
        bool expected;
        bool refused;
        lock (_gate)
        {
            expected = _expectedStop;
            refused = _refused;
        }

        if (!refused)
        {
            // A refused start has its own event.
            AppHost.RecordingLog.OnServiceStopped(expected, AppHost.Elapsed);
        }

        StopForeground(StopForegroundFlags.Remove);
        base.OnDestroy();
    }

    /// <summary>Disposes the timer of the receive counts.</summary>
    /// <param name="disposing">True when called from Dispose.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _countsTimer?.Dispose();
            _ticker?.Dispose();
            _main.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>Gets the foreground types that Android allows now: specialUse for the timers, and connectedDevice with a Bluetooth permission.</summary>
    /// <param name="context">The context.</param>
    /// <returns>The types.</returns>
    internal static ForegroundService ForegroundTypes(Context context)
    {
        ForegroundService types = ForegroundService.TypeSpecialUse;
        if (context.CheckSelfPermission(global::Android.Manifest.Permission.BluetoothConnect) == Permission.Granted
            || context.CheckSelfPermission(global::Android.Manifest.Permission.BluetoothScan) == Permission.Granted)
        {
            types |= ForegroundService.TypeConnectedDevice;
        }

        return types;
    }

    private void RestartForeground(Notification notification, ForegroundService types)
    {
        try
        {
            StartForeground(NOTIFICATION_ID, notification, types);
            _foregroundTypes = types;
        }
        catch (Java.Lang.Exception exception)
        {
            // Android refused the new type. The service keeps the type that it has.
            AppHost.RecordingLog.OnServiceNotStarted(exception.GetType(), AppHost.Elapsed);
            Manager().Notify(NOTIFICATION_ID, notification);
        }
    }

    private void StartInForeground()
    {
        RecordingNotificationBuilder.CreateChannel(this, CHANNEL_ID, GetString(Resource.String.workout_channel_name));
        WorkoutSession? session = Volatile.Read(ref s_session);
        try
        {
            // Android ends the app when a service from StartForegroundService stops before StartForeground. So the
            // service goes to the foreground also when the session ended before Android started it.
            using Notification notification = session is null
                ? RecordingNotificationBuilder.BuildEnded(this, CHANNEL_ID)
                : RecordingNotificationBuilder.Build(this, CHANNEL_ID, session, PendingFor(ACTION_PAUSE, PAUSE_REQUEST), PendingFor(ACTION_RESUME, RESUME_REQUEST));
            ForegroundService types = ForegroundTypes(this);
            StartForeground(NOTIFICATION_ID, notification, types);
            _foregroundTypes = types;
        }
        catch (Java.Lang.Exception exception)
        {
            // Android refused the service. The workout goes on in the app.
            lock (_gate)
            {
                _refused = true;
            }

            AppHost.RecordingLog.OnServiceNotStarted(exception.GetType(), AppHost.Elapsed);
            StopSelf();
            return;
        }

        if (session is null)
        {
            // The session ended before Android started the service. The stop is expected.
            lock (_gate)
            {
                _expectedStop = true;
            }

            StopSelf();
            return;
        }

        lock (_gate)
        {
            _shownState = session.State;
        }

        _ = Interlocked.Exchange(ref s_running, this);
        AppHost.RecordingLog.OnServiceStarted(session.State, AppHost.Elapsed);
        _countsTimer = new Timer(static _ => LogCounts(), state: null, s_countsEvery, s_countsEvery);
        StartTimers();
    }

    /// <summary>Keeps the timers going with the screen off: the service ticks them, and shows them in the notification.</summary>
    private void StartTimers()
    {
        _pulse = AppHost.Services.Pulse;
        _ticker = new TimerTicker(this, _pulse);
        _pulse.StatusChanged += OnTimerChanged;
        _ticker.Arm();

        // The timer may run already, for example when the service starts again in the middle of a set, so the notification shows it now.
        Refresh();
    }

    private void StopTimers()
    {
        _pulse?.StatusChanged -= OnTimerChanged;

        _ticker?.Stop();
    }

    private void OnTimerChanged(object? sender, EventArgs e)
    {
        Refresh();
    }

    private static void LogCounts()
    {
        if (AppHost.HeartRate is { } capture)
        {
            AppHost.RecordingLog.OnReceiveCounts(capture.Counts, AppHost.Elapsed);
        }
    }

    private void RunNotificationAction(string action, string? runId)
    {
        if (Running is null || AppHost.Recording is null)
        {
            // The process started again for a notification that no longer belongs to a recording.
            StopSelf();
            return;
        }

        // The recording runs the command after each change before it, so an action during a finish changes nothing and
        // never stops the service. The command reports a store failure in its result, and the store logs it.
        if (string.Equals(action, ACTION_STOP_SET, StringComparison.Ordinal))
        {
            // On the main looper, as the timers need. It stops the set and saves the real time, as Stop in the app does.
            // The run in the intent must be the run that counts now, so a late action cannot stop a later set.
            _ = AppHost.Services.Pulse.StopTimedSetAsync(Guid.TryParse(runId, out Guid run) ? run : Guid.Empty);
            return;
        }

        if (string.Equals(action, ACTION_CANCEL_SET, StringComparison.Ordinal))
        {
            // Cancel ends only the lead-in of its own run. A late cancel never saves or stops a set that went on.
            _ = AppHost.Services.Pulse.CancelLeadInAsync(Guid.TryParse(runId, out Guid cancelled) ? cancelled : Guid.Empty);
            return;
        }

        // The pause goes through the timers, so the set freezes and saves first, and the pause or resume follows to them.
        _ = string.Equals(action, ACTION_PAUSE, StringComparison.Ordinal)
            ? AppHost.Services.Pulse.PauseWorkoutAsync()
            : AppHost.Services.Pulse.ResumeWorkoutAsync();
    }

    private PendingIntent PendingFor(string action, int requestCode)
    {
        using Intent intent = new(this, typeof(RecordingService));
        _ = intent.SetAction(action);
        return PendingIntent.GetService(this, requestCode, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    private PendingIntent PendingForRun(string action, Guid runId)
    {
        // A request code of its own for each run, so the system keeps one PendingIntent for each run and a late delivery of an old one carries the old run.
        using Intent intent = new(this, typeof(RecordingService));
        _ = intent.SetAction(action);
        _ = intent.PutExtra(EXTRA_RUN, runId.ToString());
        return PendingIntent.GetService(this, (string.Equals(action, ACTION_CANCEL_SET, StringComparison.Ordinal) ? CANCEL_SET_REQUEST_BASE : STOP_SET_REQUEST_BASE) + runId.GetHashCode(), intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    private NotificationManager Manager()
    {
        return (NotificationManager)GetSystemService(NotificationService)!;
    }
}
