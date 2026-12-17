using Android.Content;
using Kynex.App;

namespace Kynex.Android.Platform;

/// <summary>
/// The requests that reach the activity from outside the app: the Finish action of the workout notification.
/// </summary>
internal static class ActivityRequests
{
    /// <summary>
    /// Shows the finish question when a notification opened the app.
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
    }
}
