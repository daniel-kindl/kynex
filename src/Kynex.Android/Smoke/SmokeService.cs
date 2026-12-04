using System;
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
    public const string ACTION_PAUSE = "io.github.danielkindl.kynex.action.PAUSE";
    public const string ACTION_RESUME = "io.github.danielkindl.kynex.action.RESUME";
    public const string ACTION_FINISH = "io.github.danielkindl.kynex.action.FINISH";

    private bool _started;

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        if (_started)
        {
            return StartCommandResult.NotSticky;
        }

        _started = true;
        try
        {
            Notification notification = BuildNotification();
            StartForeground(SmokeRun.NOTIFICATION_ID, notification, ForegroundService.TypeConnectedDevice);
            SmokeReport.Pass("service.foreground", "type=connectedDevice");
        }
        catch (Exception exception)
        {
            SmokeReport.Fail("service.foreground", exception.GetType().Name);
            SmokeRun.ServiceChecksCompleted.TrySetResult();
            return StartCommandResult.NotSticky;
        }

        _ = RunChecksAsync();
        return StartCommandResult.NotSticky;
    }

    public override void OnDestroy()
    {
        StopForeground(StopForegroundFlags.Remove);
        SmokeRun.ServiceDestroyed.TrySetResult();
        base.OnDestroy();
    }

    private async Task RunChecksAsync()
    {
        try
        {
            await CheckNotificationAsync().ConfigureAwait(false);
            await new HeartRateSensorProbe(this).RunAsync().ConfigureAwait(false);
        }
        finally
        {
            SmokeRun.ServiceChecksCompleted.TrySetResult();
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
            SmokeReport.Fail("notification.posted", "not in active notifications after 5 s");
            SmokeReport.NotRun("notification.actions", "notification not posted");
            return;
        }

        bool ongoing = (posted.Notification!.Flags & NotificationFlags.ForegroundService) != 0;
        NotificationImportance importance = manager.GetNotificationChannel(SmokeRun.CHANNEL_ID)?.Importance
            ?? NotificationImportance.None;
        if (ongoing && importance != NotificationImportance.None)
        {
            SmokeReport.Pass("notification.posted", $"foreground=true importance={importance}");
        }
        else
        {
            SmokeReport.Fail("notification.posted", $"foreground={ongoing} importance={importance}");
        }

        int actions = posted.Notification.Actions?.Count ?? 0;
        if (actions == 3)
        {
            SmokeReport.Pass("notification.actions", "pause,resume,finish");
        }
        else
        {
            SmokeReport.Fail("notification.actions", $"count={actions}");
        }
    }

    private Notification BuildNotification()
    {
        NotificationManager manager = (NotificationManager)GetSystemService(NotificationService)!;
        NotificationChannel channel = new(SmokeRun.CHANNEL_ID, GetString(Resource.String.smoke_channel_name), NotificationImportance.Low);
        manager.CreateNotificationChannel(channel);

        return new Notification.Builder(this, SmokeRun.CHANNEL_ID)
            .SetContentTitle(GetString(Resource.String.smoke_notification_title))
            .SetContentText(GetString(Resource.String.smoke_notification_text))
            .SetSmallIcon(global::Android.Resource.Drawable.StatSysDataBluetooth)
            .SetOngoing(true)
            .SetForegroundServiceBehavior((int)NotificationForegroundService.Immediate)
            .AddAction(BuildAction(ACTION_PAUSE, Resource.String.action_pause, 1))
            .AddAction(BuildAction(ACTION_RESUME, Resource.String.action_resume, 2))
            .AddAction(BuildAction(ACTION_FINISH, Resource.String.action_finish, 3))
            .Build();
    }

    private Notification.Action BuildAction(string action, int title, int requestCode)
    {
        Intent intent = new Intent(this, typeof(SmokeService)).SetAction(action);
        PendingIntent pending = PendingIntent.GetService(this, requestCode, intent, PendingIntentFlags.Immutable)!;
        return new Notification.Action.Builder(null, GetString(title), pending).Build();
    }
}
