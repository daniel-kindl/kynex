using System;
using System.Threading;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Kynex.Core.Training;

namespace Kynex.Android.Platform;

/// <summary>
/// The foreground service of type connectedDevice that keeps the process, the Bluetooth link and so the recording alive
/// while the screen is off (R-018, C-001). It shows the workout notification with Pause or Resume and Finish. Pause and
/// Resume run the session commands that the UI uses. Finish opens the app at the finish question, so a finish always
/// needs a confirmation (AC-019). The recording follows the open session: <see cref="RecordingNotification"/> starts
/// and stops this service. The service does not restart on its own after the process ended. The next launch offers
/// recovery (AC-020).
/// </summary>
[Service(Name = "dev.danielkindl.kynex.RecordingService", Exported = false, ForegroundServiceType = ForegroundService.TypeConnectedDevice)]
public sealed class RecordingService : Service
{
    /// <summary>The action that shows the notification for the open session, or changes it.</summary>
    internal const string ACTION_SHOW = "dev.danielkindl.kynex.action.SHOW";

    private const string ACTION_PAUSE = "dev.danielkindl.kynex.action.PAUSE";
    private const string ACTION_RESUME = "dev.danielkindl.kynex.action.RESUME";
    private const string CHANNEL_ID = "workout";
    private const int NOTIFICATION_ID = 2001;

    private static readonly TimeSpan s_countsEvery = TimeSpan.FromMinutes(1);
    private static RecordingService? s_running;
    private static WorkoutSession? s_session;

    private readonly Lock _gate = new();
    private Timer? _countsTimer;
    private WorkoutSessionState? _shownState;
    private bool _expectedStop;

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
    /// before the end, stops at once and shows no notification.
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
        if (action is not null && (string.Equals(action, ACTION_PAUSE, StringComparison.Ordinal) || string.Equals(action, ACTION_RESUME, StringComparison.Ordinal)))
        {
            RunNotificationAction(action);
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

    /// <summary>Changes the notification to the open session. The state change goes to the log once.</summary>
    internal void Refresh()
    {
        if (Volatile.Read(ref s_session) is not { } session)
        {
            return;
        }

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

        using Notification notification = RecordingNotificationBuilder.Build(this, CHANNEL_ID, session, PendingFor(ACTION_PAUSE, 1), PendingFor(ACTION_RESUME, 2));
        Manager().Notify(NOTIFICATION_ID, notification);
    }

    /// <summary>Stops the service because the session ended.</summary>
    internal void StopForSessionEnd()
    {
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
        _countsTimer?.Dispose();
        bool expected;
        lock (_gate)
        {
            expected = _expectedStop;
        }

        AppHost.RecordingLog.OnServiceStopped(expected, AppHost.Elapsed);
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
        }

        base.Dispose(disposing);
    }

    private void StartInForeground()
    {
        if (Volatile.Read(ref s_session) is not { } session)
        {
            StopSelf();
            return;
        }

        RecordingNotificationBuilder.CreateChannel(this, CHANNEL_ID, GetString(Resource.String.workout_channel_name));
        try
        {
            using Notification notification = RecordingNotificationBuilder.Build(this, CHANNEL_ID, session, PendingFor(ACTION_PAUSE, 1), PendingFor(ACTION_RESUME, 2));
            StartForeground(NOTIFICATION_ID, notification, ForegroundService.TypeConnectedDevice);
        }
        catch (Java.Lang.Exception exception)
        {
            // Android refuses a connectedDevice service without the Bluetooth permission. The workout goes on in the app.
            AppHost.RecordingLog.OnServiceStopped(expected: false, AppHost.Elapsed);
            _ = global::Android.Util.Log.Warn("Kynex", "RecordingServiceNotStarted exception=" + exception.GetType().FullName);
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
    }

    private static void LogCounts()
    {
        if (AppHost.HeartRate is { } capture)
        {
            AppHost.RecordingLog.OnReceiveCounts(capture.Counts, AppHost.Elapsed);
        }
    }

    private void RunNotificationAction(string action)
    {
        if (Running is null || AppHost.Recording?.SessionId is not { } sessionId)
        {
            // The process started again for a notification that no longer belongs to a recording.
            StopSelf();
            return;
        }

        // The command reports a store failure in its result, and the store logs it. The recording shows the change.
        WorkoutSessionCommands sessions = AppHost.Services.Sessions;
        _ = string.Equals(action, ACTION_PAUSE, StringComparison.Ordinal)
            ? sessions.PauseAsync(sessionId, CancellationToken.None)
            : sessions.ResumeAsync(sessionId, CancellationToken.None);
    }

    private PendingIntent PendingFor(string action, int requestCode)
    {
        using Intent intent = new(this, typeof(RecordingService));
        _ = intent.SetAction(action);
        return PendingIntent.GetService(this, requestCode, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    private NotificationManager Manager()
    {
        return (NotificationManager)GetSystemService(NotificationService)!;
    }
}
