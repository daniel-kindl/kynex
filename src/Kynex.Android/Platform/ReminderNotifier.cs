using System.Globalization;
using Android.App;
using Android.Content;
using Kynex.Core.Schedule;

namespace Kynex.Android.Platform;

/// <summary>
/// Shows a reminder as a notification in its own channel. The notification opens the app. The lock screen shows a text
/// with no routine name, so a stranger who sees the phone does not learn what the user plans. The notification replaces
/// an older one of the same assignment.
/// </summary>
/// <param name="context">The application context.</param>
internal sealed class ReminderNotifier(Context context) : IReminderNotifier
{
    private const string CHANNEL_ID = "reminders";
    private const int NOTIFICATION_ID = 3001;
    private const int OPEN_REQUEST = 30;

    /// <inheritdoc/>
    public bool IsBlocked => !Manager().AreNotificationsEnabled();

    /// <inheritdoc/>
    public ReminderShowOutcome Show(ReminderOccurrence occurrence)
    {
        System.ArgumentNullException.ThrowIfNull(occurrence);
        NotificationManager manager = Manager();
        if (!manager.AreNotificationsEnabled())
        {
            return ReminderShowOutcome.Blocked;
        }

        try
        {
            using NotificationChannel channel = new(CHANNEL_ID, context.GetString(Resource.String.reminder_channel_name), NotificationImportance.Default);
            manager.CreateNotificationChannel(channel);
            if (manager.GetNotificationChannel(CHANNEL_ID)?.Importance == NotificationImportance.None)
            {
                return ReminderShowOutcome.Blocked;
            }

            using Notification notification = Build(occurrence);
            manager.Notify(occurrence.AssignmentId.ToString("N", CultureInfo.InvariantCulture), NOTIFICATION_ID, notification);
            return ReminderShowOutcome.Shown;
        }
        catch (Java.Lang.Exception)
        {
            return ReminderShowOutcome.Failed;
        }
    }

    private static PendingIntent OpenIntent(Context context)
    {
        using Intent intent = new(context, typeof(MainActivity));
        _ = intent.AddFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        return PendingIntent.GetActivity(context, OPEN_REQUEST, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    private Notification Build(ReminderOccurrence occurrence)
    {
        using Notification.Builder publicBuilder = new(context, CHANNEL_ID);
        using Notification publicVersion = publicBuilder
            .SetContentTitle(context.GetString(Resource.String.reminder_title))
            .SetContentText(context.GetString(Resource.String.reminder_public_text))
            .SetSmallIcon(Resource.Drawable.ic_stat_kynex)
            .Build();
        using PendingIntent open = OpenIntent(context);
        using Notification.Builder builder = new(context, CHANNEL_ID);
        return builder
            .SetContentTitle(context.GetString(Resource.String.reminder_title))
            .SetContentText(string.Format(CultureInfo.CurrentCulture, context.GetString(Resource.String.reminder_text), occurrence.RoutineName))
            .SetSmallIcon(Resource.Drawable.ic_stat_kynex)
            .SetCategory(Notification.CategoryReminder)
            .SetVisibility(NotificationVisibility.Private)
            .SetPublicVersion(publicVersion)
            .SetContentIntent(open)
            .SetAutoCancel(autoCancel: true)
            .Build();
    }

    private NotificationManager Manager()
    {
        return (NotificationManager)context.GetSystemService(Context.NotificationService)!;
    }
}
