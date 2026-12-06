using System;
using System.Threading.Tasks;
using Android.App;
using Kynex.App;

namespace Kynex.Android.Platform;

/// <summary>
/// Asks for the Health Connect permissions of the sync through the activity that shows. Health Connect shows its own
/// permission screen. Without an activity, the request completes at once and changes nothing.
/// </summary>
internal sealed class ActivityHealthConnectAccess : IHealthConnectAccess
{
    /// <summary>The request code of the Health Connect permission request.</summary>
    public const int REQUEST_CODE = 5;

    private WeakReference<Activity>? _activity;
    private TaskCompletionSource? _pending;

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
        activity.RequestPermissions(HealthConnectPermissions.Requested, REQUEST_CODE);
        return pending.Task;
    }

    /// <summary>Reports that the user answered the request. The caller then starts a sync.</summary>
    public void Answered()
    {
        _ = _pending?.TrySetResult();
        _pending = null;
    }
}
