using System;
using System.Threading;
using System.Threading.Tasks;
using Android;
using Android.App;
using Android.Content;
using Kynex.App;

namespace Kynex.Android.Platform;

/// <summary>
/// The one requester of the notification permission in the process, so that the permission has one request code, one
/// pending request and one answer. The workout notification asks once when it first shows. Without the permission the
/// recording goes on, but the workout notification does not show (the active workout says so). The schedule screen asks
/// when the user turns the reminders on. An asker that comes while a request waits gets the same answer, and the user sees
/// one question. Each answer refreshes the workout notification, so a permission that the user grants shows it at once.
/// </summary>
internal sealed class ActivityNotificationAccess : IReminderAccess
{
    /// <summary>The request code of the notification permission request.</summary>
    public const int REQUEST_CODE = 4;

    private readonly Lock _gate = new();
    private WeakReference<Activity>? _activity;
    private TaskCompletionSource? _pending;
    private bool _askedForWorkout;

    /// <inheritdoc/>
    public bool NotificationsAllowed => ((NotificationManager)Application.Context.GetSystemService(Context.NotificationService)!).AreNotificationsEnabled();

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
        lock (_gate)
        {
            if (_askedForWorkout || _activity?.TryGetTarget(out _) != true)
            {
                return;
            }

            _askedForWorkout = true;
        }

        _ = RequestAsync();
    }

    /// <summary>
    /// Asks for the permission on the UI thread. Without an activity, the task completes at once and changes nothing.
    /// After two refusals Android shows no question, and the task completes with no change.
    /// </summary>
    /// <returns>A task that completes when the user answered.</returns>
    public Task RequestAsync()
    {
        Activity? activity = null;
        TaskCompletionSource pending;
        lock (_gate)
        {
            if (_pending is not null)
            {
                return _pending.Task;
            }

            if (_activity is null || !_activity.TryGetTarget(out activity))
            {
                return Task.CompletedTask;
            }

            pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending = pending;
        }

        activity.RunOnUiThread(() => activity.RequestPermissions([Manifest.Permission.PostNotifications], REQUEST_CODE));
        return pending.Task;
    }

    /// <summary>Reports that the user answered. It completes the request that waits, and shows the workout notification when the service already runs.</summary>
    public void Answered()
    {
        TaskCompletionSource? pending;
        lock (_gate)
        {
            pending = _pending;
            _pending = null;
        }

        _ = pending?.TrySetResult();
        RecordingService.Running?.Refresh();
    }
}
