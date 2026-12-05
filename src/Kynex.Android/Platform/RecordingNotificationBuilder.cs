using System;
using Android.App;
using Android.Content;
using Kynex.Core.Training;

namespace Kynex.Android.Platform;

/// <summary>
/// Builds the workout notification: the state, the active time as a chronometer, Pause or Resume, and Finish. Finish
/// opens the app at the finish question (AC-019). Each text comes from the Android string resources (C-010).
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
        bool paused = session.State == WorkoutSessionState.Paused;
        using Notification.Action toggle = paused
            ? Action(context, Resource.String.action_resume, resume)
            : Action(context, Resource.String.action_pause, pause);
        using Notification.Action finish = Action(context, Resource.String.action_finish, ActivityIntent(context, FINISH_REQUEST, finish: true));
        using Notification.Builder builder = new(context, channelId);
        _ = builder
            .SetContentTitle(context.GetString(paused ? Resource.String.workout_paused_title : Resource.String.workout_active_title))
            .SetContentText(context.GetString(paused ? Resource.String.workout_paused_text : Resource.String.workout_active_text))
            .SetSmallIcon(global::Android.Resource.Drawable.StatSysDataBluetooth)
            .SetContentIntent(ActivityIntent(context, OPEN_REQUEST, finish: false))
            .SetOngoing(ongoing: true)
            .SetOnlyAlertOnce(onlyAlertOnce: true)
            .SetForegroundServiceBehavior((int)NotificationForegroundService.Immediate)
            .AddAction(toggle)
            .AddAction(finish);
        if (!paused)
        {
            // The chronometer counts from the start of the active time, so it shows the active time of the workout.
            TimeSpan active = session.GetActiveDuration(AppHost.Clock.GetUtcNow());
            long when = Java.Lang.JavaSystem.CurrentTimeMillis() - (long)active.TotalMilliseconds;
            _ = builder.SetUsesChronometer(b: true).SetShowWhen(show: true).SetWhen(when);
        }

        return builder.Build();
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
            .SetSmallIcon(global::Android.Resource.Drawable.StatSysDataBluetooth)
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
