using System;
using System.Threading.Tasks;
using Android;
using Android.App;
using Android.Content;
using Kynex.App;

namespace Kynex.Android.Platform;

/// <summary>
/// Asks for the notification permission through the activity that shows, when the user turns reminders on. The activity
/// attaches itself and sends the result of its permission request back. Without an activity, the request completes at
/// once and changes nothing. After two refusals Android shows no question, and the request completes with no change.
/// </summary>
internal sealed class ActivityReminderAccess : IReminderAccess
{
    private const int REQUEST_CODE = 5;

    private WeakReference<Activity>? _activity;
    private TaskCompletionSource? _pending;

    /// <inheritdoc/>
    public bool NotificationsAllowed => ((NotificationManager)Application.Context.GetSystemService(Context.NotificationService)!).AreNotificationsEnabled();

    /// <summary>Attaches the activity that shows.</summary>
    /// <param name="activity">The activity.</param>
    public void Attach(Activity activity)
    {
        _activity = new WeakReference<Activity>(activity);
    }

    /// <inheritdoc/>
    public Task RequestAsync()
    {
        if (_activity is null || !_activity.TryGetTarget(out Activity? activity))
        {
            return Task.CompletedTask;
        }

        _ = _pending?.TrySetResult();
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending = pending;
        activity.RequestPermissions([Manifest.Permission.PostNotifications], REQUEST_CODE);
        return pending.Task;
    }

    /// <summary>Reports that the user answered the request, when the request code is the one of this request.</summary>
    /// <param name="requestCode">The request code of the permission result.</param>
    /// <returns>True when the result answered the request for reminders.</returns>
    public bool Answered(int requestCode)
    {
        if (requestCode != REQUEST_CODE)
        {
            return false;
        }

        _ = _pending?.TrySetResult();
        _pending = null;
        return true;
    }
}
