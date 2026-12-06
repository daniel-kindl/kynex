using System.Globalization;
using Android.App;
using Android.Content;
using Kynex.Core.Schedule;

namespace Kynex.Android.Platform;

/// <summary>
/// Shows a reminder as a notification in its own channel. The notification opens the app. The lock screen shows a text
/// with no routine name, so a stranger who sees the phone does not learn what the user plans. The notification replaces
/// an older one of the same assignment. The user can block the notifications of the app or only this channel. Both count
/// as blocked, and the check reads that before it stores the decision, so a blocked reminder is never recorded as shown.
/// </summary>
/// <param name="context">The application context.</param>
internal sealed class ReminderNotifier(Context context) : IReminderNotifier
{
    private const string CHANNEL_ID = "reminders";
    private const int NOTIFICATION_ID = 3001;
    private const int OPEN_REQUEST = 30;

    /// <inheritdoc/>
    public bool IsBlocked
    {
        get
        {
            NotificationManager manager = Manager();
            return !manager.AreNotificationsEnabled() || ChannelBlocked(manager);
        }
    }

    /// <inheritdoc/>
    public ReminderShowOutcome Show(ReminderOccurrence occurrence)
    {
        System.ArgumentNullException.ThrowIfNull(occurrence);
        if (IsBlocked)
        {
            return ReminderShowOutcome.Blocked;
        }

        try
        {
            using Notification notification = Build(occurrence);
            Manager().Notify(occurrence.AssignmentId.ToString("N", CultureInfo.InvariantCulture), NOTIFICATION_ID, notification);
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

    /// <summary>
    /// Creates the channel when it does not exist, and tells whether the user turned the channel off. A channel that
    /// exists keeps the settings of the user, so creating it again changes nothing. A failure of the platform counts as not
    /// blocked, and the show then reports the failure.
    /// </summary>
    /// <param name="manager">The notification manager.</param>
    /// <returns>True when the user turned the channel off.</returns>
    private bool ChannelBlocked(NotificationManager manager)
    {
        try
        {
            using NotificationChannel created = new(CHANNEL_ID, context.GetString(Resource.String.reminder_channel_name), NotificationImportance.Default);
            manager.CreateNotificationChannel(created);
            using NotificationChannel? channel = manager.GetNotificationChannel(CHANNEL_ID);
            return channel?.Importance == NotificationImportance.None;
        }
        catch (Java.Lang.Exception)
        {
            return false;
        }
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
