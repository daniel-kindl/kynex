using Android.App;
using Android.Content;
using Kynex.Core.Updates;

namespace Kynex.Android.Platform;

/// <summary>
/// The update notifications: the optional notice of a new version (R-045) and the notification of the download job.
/// Each opens the update screen. Each text comes from the Android string resources (C-010). The notice shows only when
/// Android allows notifications for Kynex.
/// </summary>
/// <param name="context">The application context.</param>
/// <param name="access">Asks for the notification permission through the activity that shows.</param>
internal sealed class UpdateNotifier(Context context, ActivityNotificationAccess access) : IUpdateNotifier
{
    /// <summary>The intent extra that asks the activity to show the update screen.</summary>
    public const string UPDATES_EXTRA = "dev.danielkindl.kynex.extra.UPDATES";

    /// <summary>The notification identifier of the download job.</summary>
    public const int DOWNLOAD_ID = 2102;

    private const string CHANNEL_ID = "updates";
    private const int AVAILABLE_ID = 2101;
    private const int OPEN_REQUEST = 20;
    private const int CANCEL_REQUEST = 21;
    private const int PERCENT = 100;

    /// <inheritdoc/>
    public void ShowAvailable(UpdateCandidate candidate)
    {
        System.ArgumentNullException.ThrowIfNull(candidate);
        NotificationManager manager = (NotificationManager)context.GetSystemService(Context.NotificationService)!;
        if (!manager.AreNotificationsEnabled())
        {
            return;
        }

        CreateChannel(context);
        using Java.Lang.String version = new(candidate.Manifest.Version.ToString());
        using PendingIntent open = OpenUpdates(context);
        using Notification.Builder builder = new(context, CHANNEL_ID);
        _ = builder
            .SetContentTitle(context.GetString(Resource.String.update_available_title, version))
            .SetContentText(context.GetString(Resource.String.update_available_text))
            .SetSmallIcon(Resource.Drawable.ic_stat_kynex)
            .SetContentIntent(open)
            .SetAutoCancel(autoCancel: true);
        using Notification notification = builder.Build();
        manager.Notify(AVAILABLE_ID, notification);
    }

    /// <inheritdoc/>
    public void RequestAccess()
    {
        NotificationManager manager = (NotificationManager)context.GetSystemService(Context.NotificationService)!;
        if (!manager.AreNotificationsEnabled())
        {
            access.RequestOnce();
        }
    }

    /// <summary>Creates the notification channel of the updates. A second call changes nothing.</summary>
    /// <param name="context">The context.</param>
    public static void CreateChannel(Context context)
    {
        NotificationManager manager = (NotificationManager)context.GetSystemService(Context.NotificationService)!;
        using NotificationChannel channel = new(CHANNEL_ID, context.GetString(Resource.String.update_channel_name), NotificationImportance.Low);
        manager.CreateNotificationChannel(channel);
    }

    /// <summary>Builds the notification of the download job, with the measured progress when Kynex knows it.</summary>
    /// <param name="context">The context of the job.</param>
    /// <param name="progress">The progress, or null before the first bytes.</param>
    /// <returns>The notification.</returns>
    public static Notification BuildDownload(Context context, DownloadProgress? progress)
    {
        int percent = progress is { Total: > 0 } known ? (int)(PERCENT * known.Bytes / known.Total) : 0;
        using PendingIntent open = OpenUpdates(context);
        using PendingIntent cancel = CancelDownload(context);
        using Notification.Action.Builder action = new(icon: null, context.GetString(Resource.String.update_download_cancel), cancel);
        using Notification.Action cancelAction = action.Build();
        using Notification.Builder builder = new(context, CHANNEL_ID);
        _ = builder
            .AddAction(cancelAction)
            .SetContentTitle(context.GetString(Resource.String.update_download_title))
            .SetContentText(context.GetString(Resource.String.update_download_text))
            .SetSmallIcon(Resource.Drawable.ic_stat_kynex)
            .SetContentIntent(open)
            .SetOngoing(ongoing: true)
            .SetOnlyAlertOnce(onlyAlertOnce: true)
            .SetProgress(PERCENT, percent, progress is null);
        return builder.Build();
    }

    private static PendingIntent CancelDownload(Context context)
    {
        using Intent intent = new(context, typeof(UpdateCancelReceiver));
        return PendingIntent.GetBroadcast(context, CANCEL_REQUEST, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    private static PendingIntent OpenUpdates(Context context)
    {
        using Intent intent = new(context, typeof(MainActivity));
        _ = intent.AddFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        _ = intent.PutExtra(UPDATES_EXTRA, value: true);
        return PendingIntent.GetActivity(context, OPEN_REQUEST, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }
}
