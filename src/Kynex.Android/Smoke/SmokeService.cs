using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Service.Notification;

namespace Kynex.Android.Smoke;

/// <summary>
/// Foreground service of type connectedDevice. It owns the BLE connection, as the
/// recording service will (C-001), and posts the workout notification with actions.
/// </summary>
[Service(Exported = false, ForegroundServiceType = ForegroundService.TypeConnectedDevice)]
public sealed class SmokeService : Service
{
    private const string ACTION_PAUSE = "dev.danielkindl.kynex.action.PAUSE";
    private const string ACTION_RESUME = "dev.danielkindl.kynex.action.RESUME";
    private const string ACTION_FINISH = "dev.danielkindl.kynex.action.FINISH";

    private bool _started;

    /// <summary>The service does not support binding.</summary>
    /// <param name="intent">The bind intent.</param>
    /// <returns>Always null.</returns>
    public override IBinder? OnBind(Intent? intent)
    {
        return null;
    }

    /// <summary>Starts the foreground service once and runs the service checks.</summary>
    /// <param name="intent">The start intent.</param>
    /// <param name="flags">The start flags.</param>
    /// <param name="startId">The start ID.</param>
    /// <returns>Always <see cref="StartCommandResult.NotSticky"/>.</returns>
    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (_started)
        {
            return StartCommandResult.NotSticky;
        }

        _started = true;
        try
        {
            using Notification notification = BuildNotification();
            StartForeground(SmokeRun.NOTIFICATION_ID, notification, ForegroundService.TypeConnectedDevice);
            SmokeReport.Pass(SmokeChecks.SERVICE_FOREGROUND, "type=connectedDevice");
        }
        catch (Java.Lang.Exception exception)
        {
            SmokeReport.Fail(SmokeChecks.SERVICE_FOREGROUND, exception.GetType().Name);
            _ = SmokeRun.ServiceChecksCompleted.TrySetResult();
            return StartCommandResult.NotSticky;
        }

        _ = RunChecksAsync();
        return StartCommandResult.NotSticky;
    }

    /// <summary>Removes the notification and reports that the service stopped.</summary>
    public override void OnDestroy()
    {
        StopForeground(StopForegroundFlags.Remove);
        _ = SmokeRun.ServiceDestroyed.TrySetResult();
        base.OnDestroy();
    }

    private async Task RunChecksAsync()
    {
        try
        {
            await CheckNotificationAsync().ConfigureAwait(false);
            await new TimerProbe(this).RunAsync().ConfigureAwait(false);
            await new HeartRateSensorProbe(this).RunAsync().ConfigureAwait(false);
        }
        finally
        {
            _ = SmokeRun.ServiceChecksCompleted.TrySetResult();
        }
    }

    private async Task CheckNotificationAsync()
    {
        // The system posts the foreground notification asynchronously after StartForeground.
        NotificationManager manager = (NotificationManager)GetSystemService(NotificationService)!;
        StatusBarNotification? posted = null;
        for (int attempt = 0; attempt < 50 && posted is null; attempt++)
        {
            posted = manager.GetActiveNotifications()?.FirstOrDefault(active => active.Id == SmokeRun.NOTIFICATION_ID);
            if (posted is null)
            {
                await Task.Delay(100).ConfigureAwait(false);
            }
        }

        if (posted is null)
        {
            SmokeReport.Fail(SmokeChecks.NOTIFICATION_POSTED, "not in active notifications after 5 s");
            SmokeReport.NotRun(SmokeChecks.NOTIFICATION_ACTIONS, "notification not posted");
            return;
        }

        bool ongoing = posted.Notification!.Flags.HasFlag(NotificationFlags.ForegroundService);
        NotificationImportance importance = manager.GetNotificationChannel(SmokeRun.CHANNEL_ID)?.Importance
            ?? NotificationImportance.None;
        if (ongoing && importance != NotificationImportance.None)
        {
            SmokeReport.Pass(SmokeChecks.NOTIFICATION_POSTED, $"foreground=true importance={importance}");
        }
        else
        {
            SmokeReport.Fail(SmokeChecks.NOTIFICATION_POSTED, $"foreground={ongoing} importance={importance}");
        }

        int actions = posted.Notification.Actions?.Count ?? 0;
        if (actions == 3)
        {
            SmokeReport.Pass(SmokeChecks.NOTIFICATION_ACTIONS, "pause,resume,finish");
        }
        else
        {
            SmokeReport.Fail(SmokeChecks.NOTIFICATION_ACTIONS, string.Create(CultureInfo.InvariantCulture, $"count={actions}"));
        }
    }

    private Notification BuildNotification()
    {
        NotificationManager manager = (NotificationManager)GetSystemService(NotificationService)!;
        using (NotificationChannel channel = new(SmokeRun.CHANNEL_ID, GetString(Resource.String.smoke_channel_name), NotificationImportance.Low))
        {
            manager.CreateNotificationChannel(channel);
        }

        using Notification.Action pause = BuildAction(ACTION_PAUSE, Resource.String.action_pause, 1);
        using Notification.Action resume = BuildAction(ACTION_RESUME, Resource.String.action_resume, 2);
        using Notification.Action finish = BuildAction(ACTION_FINISH, Resource.String.action_finish, 3);
        using Notification.Builder builder = new(this, SmokeRun.CHANNEL_ID);
        _ = builder
            .SetContentTitle(GetString(Resource.String.smoke_notification_title))!
            .SetContentText(GetString(Resource.String.smoke_notification_text))!
            .SetSmallIcon(Resource.Drawable.ic_stat_kynex)!
            .SetOngoing(ongoing: true)!
            .SetForegroundServiceBehavior((int)NotificationForegroundService.Immediate)!
            .AddAction(pause)!
            .AddAction(resume)!
            .AddAction(finish);
        return builder.Build();
    }

    private Notification.Action BuildAction(string action, int title, int requestCode)
    {
        using Intent intent = new(this, typeof(SmokeService));
        _ = intent.SetAction(action);
        PendingIntent pending = PendingIntent.GetService(this, requestCode, intent, PendingIntentFlags.Immutable)!;
        using Notification.Action.Builder builder = new(icon: null, GetString(title), pending);
        return builder.Build();
    }
}
