using System;
using Android.App;
using Android.Content;
using Kynex.App;
using Kynex.Core.Training;

namespace Kynex.Android.Platform;

/// <summary>
/// Builds the workout notification: the state, the active time as a chronometer, Pause or Resume, and Finish. Finish
/// opens the app at the finish question (R16). Each text comes from the Android string resources (C-010).
/// </summary>
internal static class RecordingNotificationBuilder
{
    /// <summary>The intent extra that asks the activity to show the finish question.</summary>
    public const string FINISH_EXTRA = "dev.danielkindl.kynex.extra.FINISH";

    private const int OPEN_REQUEST = 10;
    private const int FINISH_REQUEST = 11;

    /// <summary>Creates the notification channel of the workout. A second call changes nothing.</summary>
    /// <param name="context">The context.</param>
    /// <param name="channelId">The channel identifier.</param>
    /// <param name="name">The name of the channel for the user.</param>
    public static void CreateChannel(Context context, string channelId, string name)
    {
        NotificationManager manager = (NotificationManager)context.GetSystemService(Context.NotificationService)!;
        using NotificationChannel channel = new(channelId, name, NotificationImportance.Low);
        manager.CreateNotificationChannel(channel);
    }

    /// <summary>Builds the notification for an open session.</summary>
    /// <param name="context">The context of the service.</param>
    /// <param name="channelId">The channel identifier.</param>
    /// <param name="session">The open session.</param>
    /// <param name="pause">The intent of Pause.</param>
    /// <param name="resume">The intent of Resume.</param>
    /// <returns>The notification.</returns>
    public static Notification Build(Context context, string channelId, WorkoutSession session, PendingIntent pause, PendingIntent resume)
    {
        return Build(context, channelId, session, pause, resume, TimerStatus.None, stop: null);
    }

    /// <summary>
    /// Builds the notification for an open session. While a timed set or a rest counts, the system chronometer shows the
    /// countdown, or the count up of the overtime, so Kynex posts no update for each second. A timed set has a Stop action.
    /// </summary>
    /// <param name="context">The context of the service.</param>
    /// <param name="channelId">The channel identifier.</param>
    /// <param name="session">The open session.</param>
    /// <param name="pause">The intent of Pause.</param>
    /// <param name="resume">The intent of Resume.</param>
    /// <param name="timer">The timer that counts, or <see cref="TimerStatus.None"/>.</param>
    /// <param name="stop">The intent of Stop, or null.</param>
    /// <returns>The notification.</returns>
    public static Notification Build(Context context, string channelId, WorkoutSession session, PendingIntent pause, PendingIntent resume, TimerStatus timer, PendingIntent? stop)
    {
        bool paused = session.State == WorkoutSessionState.Paused;
        using Notification.Action toggle = paused
            ? Action(context, Resource.String.action_resume, resume)
            : Action(context, Resource.String.action_pause, pause);
        using Notification.Action finish = Action(context, Resource.String.action_finish, ActivityIntent(context, FINISH_REQUEST, finish: true));
        using Notification.Builder builder = new(context, channelId);
        _ = builder
            .SetContentTitle(context.GetString(paused ? Resource.String.workout_paused_title : Resource.String.workout_active_title))
            .SetContentText(context.GetString(paused ? Resource.String.workout_paused_text : Resource.String.workout_active_text))
            .SetSmallIcon(Resource.Drawable.ic_stat_kynex)
            .SetContentIntent(ActivityIntent(context, OPEN_REQUEST, finish: false))
            .SetOngoing(ongoing: true)
            .SetOnlyAlertOnce(onlyAlertOnce: true)
            .SetForegroundServiceBehavior((int)NotificationForegroundService.Immediate)
            .AddAction(toggle)
            .AddAction(finish);
        if (!paused && timer.Kind != TimerKind.None)
        {
            AddTimer(context, builder, timer, stop);
        }
        else if (!paused)
        {
            // The chronometer counts from the start of the active time, so it shows the active time of the workout.
            TimeSpan active = session.GetActiveDuration(AppHost.Clock.GetUtcNow());
            long when = Java.Lang.JavaSystem.CurrentTimeMillis() - (long)active.TotalMilliseconds;
            _ = builder.SetUsesChronometer(b: true).SetShowWhen(show: true).SetWhen(when);
        }

        return builder.Build();
    }

    /// <summary>
    /// Shows a timer in a notification: the name, the state and the chronometer in the countdown or the count-up mode. The
    /// chronometer counts on the clock of the system, so a later update is needed only when the timer changes its state. A
    /// timed set has a Stop action, which is Cancel in the lead-in.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="builder">The builder of the notification.</param>
    /// <param name="timer">The timer that counts.</param>
    /// <param name="stop">The intent of Stop, or null.</param>
    public static void AddTimer(Context context, Notification.Builder builder, TimerStatus timer, PendingIntent? stop)
    {
        ArgumentNullException.ThrowIfNull(timer);
        using Java.Lang.String name = new(timer.Name);
        using Java.Lang.Integer number = Java.Lang.Integer.ValueOf(timer.SetNumber);
        _ = builder
            .SetContentTitle(timer.Kind == TimerKind.Rest ? context.GetString(Resource.String.timer_rest_title) : context.GetString(Resource.String.timer_set_title, name, number))
            .SetContentText(context.GetString(timer.Kind switch
            {
                TimerKind.LeadIn => Resource.String.timer_lead_in_text,
                TimerKind.Run => Resource.String.timer_run_text,
                TimerKind.Overtime => Resource.String.timer_overtime_text,
                TimerKind.None or TimerKind.Rest => Resource.String.timer_rest_text,
                _ => Resource.String.timer_rest_text,
            }));
        long now = Java.Lang.JavaSystem.CurrentTimeMillis();
        long when = timer.CountsDown ? now + (long)timer.Time.TotalMilliseconds : now - (long)timer.Time.TotalMilliseconds;
        _ = builder.SetUsesChronometer(b: true).SetChronometerCountDown(countDown: timer.CountsDown).SetShowWhen(show: true).SetWhen(when);
        if (timer.CanStop && stop is not null)
        {
            using Notification.Action action = Action(context, timer.Kind == TimerKind.LeadIn ? Resource.String.action_cancel_set : Resource.String.action_stop_set, stop);
            _ = builder.AddAction(action);
        }
    }

    /// <summary>
    /// Builds the short notification of a service that Android started after the session ended. The service shows it
    /// only for the moment between its start in the foreground and its stop.
    /// </summary>
    /// <param name="context">The context of the service.</param>
    /// <param name="channelId">The channel identifier.</param>
    /// <returns>The notification.</returns>
    public static Notification BuildEnded(Context context, string channelId)
    {
        using Notification.Builder builder = new(context, channelId);
        _ = builder
            .SetContentTitle(context.GetString(Resource.String.app_name))
            .SetSmallIcon(Resource.Drawable.ic_stat_kynex)
            .SetOnlyAlertOnce(onlyAlertOnce: true);
        return builder.Build();
    }

    private static Notification.Action Action(Context context, int title, PendingIntent intent)
    {
        using Notification.Action.Builder builder = new(icon: null, context.GetString(title), intent);
        return builder.Build();
    }

    private static PendingIntent ActivityIntent(Context context, int requestCode, bool finish)
    {
        using Intent intent = new(context, typeof(MainActivity));
        _ = intent.AddFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        if (finish)
        {
            _ = intent.PutExtra(FINISH_EXTRA, value: true);
        }

        return PendingIntent.GetActivity(context, requestCode, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }
}
