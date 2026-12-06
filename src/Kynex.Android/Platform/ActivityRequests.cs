using Android.Content;
using Kynex.App;

namespace Kynex.Android.Platform;

/// <summary>
/// The requests that reach the activity from outside the app: the Finish action of the workout notification, a tap on
/// an update notification, and the return of the user to the app.
/// </summary>
internal static class ActivityRequests
{
    /// <summary>Shows the finish question or the update screen when a notification opened the app.</summary>
    /// <param name="intent">The intent that opened the activity.</param>
    /// <param name="app">The workout app, or null when the activity shows no app.</param>
    public static void OnIntent(Intent? intent, WorkoutApp? app)
    {
        if (intent is null || app is null)
        {
            return;
        }

        if (intent.GetBooleanExtra(RecordingNotificationBuilder.FINISH_EXTRA, defaultValue: false))
        {
            intent.RemoveExtra(RecordingNotificationBuilder.FINISH_EXTRA);
            app.RequestFinish();
        }

        if (intent.GetBooleanExtra(UpdateNotifier.UPDATES_EXTRA, defaultValue: false))
        {
            intent.RemoveExtra(UpdateNotifier.UPDATES_EXTRA);
            app.RequestUpdates();
        }
    }

    /// <summary>Checks the reminders, and runs the update check that is due, when the user returns to the app.</summary>
    /// <param name="app">The workout app, or null when the activity shows no app.</param>
    public static void OnResumed(WorkoutApp? app)
    {
        if (app is not null)
        {
            app.CheckReminders();
            UpdateHost.OnResumed();
        }
    }
}
