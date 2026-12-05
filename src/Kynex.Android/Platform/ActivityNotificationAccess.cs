using System;
using System.Threading;
using Android;
using Android.App;

namespace Kynex.Android.Platform;

/// <summary>
/// Asks once per process for the notification permission through the activity that shows. Without the permission the
/// recording goes on, but the workout notification does not show (the active workout says so).
/// </summary>
internal sealed class ActivityNotificationAccess
{
    /// <summary>The request code of the notification permission request.</summary>
    public const int REQUEST_CODE = 4;

    private readonly Lock _gate = new();
    private WeakReference<Activity>? _activity;
    private bool _asked;

    /// <summary>Attaches the activity that shows.</summary>
    /// <param name="activity">The activity.</param>
    public void Attach(Activity activity)
    {
        lock (_gate)
        {
            _activity = new WeakReference<Activity>(activity);
        }
    }

    /// <summary>Asks for the permission on the UI thread, the first time only. Without an activity, it does nothing.</summary>
    public void RequestOnce()
    {
        Activity? activity;
        lock (_gate)
        {
            if (_asked || _activity is null || !_activity.TryGetTarget(out activity))
            {
                return;
            }

            _asked = true;
        }

        activity.RunOnUiThread(() => activity.RequestPermissions([Manifest.Permission.PostNotifications], REQUEST_CODE));
    }

    /// <summary>Shows the notification after the user answered, when the service already runs.</summary>
    public static void Answered()
    {
        RecordingService.Running?.Refresh();
    }
}
