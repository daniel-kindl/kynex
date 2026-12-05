using System;
using System.Threading.Tasks;
using Android;
using Android.App;
using Kynex.App;

namespace Kynex.Android.Platform;

/// <summary>
/// Asks for the Bluetooth permissions through the activity that shows. The activity attaches itself and sends the
/// result of its permission request back. Without an activity, the request completes at once and changes nothing.
/// </summary>
internal sealed class ActivityBluetoothAccess : IBluetoothAccess
{
    /// <summary>The request code of the Bluetooth permission request.</summary>
    public const int REQUEST_CODE = 3;

    private static readonly string[] s_permissions = [Manifest.Permission.BluetoothScan, Manifest.Permission.BluetoothConnect];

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
        activity.RequestPermissions(s_permissions, REQUEST_CODE);
        return pending.Task;
    }

    /// <summary>
    /// Reports that the user answered the request. The recording syncs again, so a grant starts the recording service
    /// for an open workout.
    /// </summary>
    public void Answered()
    {
        _ = _pending?.TrySetResult();
        _pending = null;
        AppHost.Recording?.SyncLater();
    }
}
