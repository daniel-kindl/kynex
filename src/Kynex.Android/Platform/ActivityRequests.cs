using System;
using Android.App;
using Android.Content;
using Kynex.App;

namespace Kynex.Android.Platform;

/// <summary>
/// The requests that reach the activity from outside the app: the Finish action of the workout notification, a tap on
/// an update notification, the privacy screen that Health Connect opens, and the return of the user to the app.
/// </summary>
internal static class ActivityRequests
{
    /// <summary>The action of the intent with which Health Connect opens the privacy rationale.</summary>
    private const string VIEW_PERMISSION_USAGE = "android.intent.action.VIEW_PERMISSION_USAGE";

    /// <summary>
    /// Tells whether Health Connect opened the app from its permission screen to show the privacy screen. Health Connect
    /// starts the ViewPermissionUsageActivity alias of the main activity for it, in the task of its permission request.
    /// </summary>
    /// <param name="intent">The intent.</param>
    /// <returns>True for the privacy intent of Health Connect.</returns>
    public static bool IsHealthPrivacy(Intent? intent)
    {
        return string.Equals(intent?.Action, VIEW_PERMISSION_USAGE, StringComparison.Ordinal);
    }

    /// <summary>
    /// Shows only the privacy screen, and closes the activity when the user leaves the screen. Health Connect then shows
    /// again, and the privacy screen never stays in the Kynex task (issue #71).
    /// </summary>
    /// <param name="activity">The activity that Health Connect started.</param>
    /// <param name="app">The app of the activity.</param>
    public static void LaunchHealthPrivacy(Activity activity, WorkoutApp app)
    {
        app.Left += (_, _) => activity.Finish();
        app.LaunchHealthPrivacy();
    }

    /// <summary>
    /// Shows the finish question or the update screen when a notification opened the app, and the privacy screen when
    /// Health Connect opened the main instance that shows.
    /// </summary>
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

        if (IsHealthPrivacy(intent))
        {
            app.RequestHealthPrivacy();
        }
    }

    /// <summary>
    /// Checks the reminders, runs the update check that is due, and ends a Health Connect request that got no answer,
    /// when the user returns to the app.
    /// </summary>
    /// <param name="app">The workout app, or null when the activity shows no app.</param>
    public static void OnResumed(WorkoutApp? app)
    {
        if (app is not null)
        {
            HealthConnectHost.Access.Returned();
            app.CheckReminders();
            UpdateHost.OnResumed();
        }
    }
}
