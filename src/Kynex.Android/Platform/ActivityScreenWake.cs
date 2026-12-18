using System;
using System.Threading;
using Android.App;
using Android.Views;
using Kynex.Core.Recording;

namespace Kynex.Android.Platform;

/// <summary>
/// Keeps the screen on while a workout is active, with the keep-screen-on flag of the activity window. The flag holds
/// only while Kynex shows, needs no permission, and the power button still locks. The recording calls it from any
/// thread; the window changes on the UI thread. The flag belongs to one window, so the state stays here and applies again
/// to each activity that attaches.
/// </summary>
internal sealed class ActivityScreenWake : IScreenWake
{
    private readonly Lock _gate = new();
    private WeakReference<Activity>? _activity;
    private bool _keepOn;

    /// <summary>Attaches the activity that shows, and gives its window the current state.</summary>
    /// <param name="activity">The activity.</param>
    public void Attach(Activity activity)
    {
        lock (_gate)
        {
            _activity = new WeakReference<Activity>(activity);
        }

        Apply(activity);
    }

    /// <inheritdoc/>
    public void KeepOn(bool keepOn)
    {
        Activity? activity = null;
        lock (_gate)
        {
            _keepOn = keepOn;
            if (_activity?.TryGetTarget(out activity) != true)
            {
                return;
            }
        }

        Apply(activity!);
    }

    /// <summary>
    /// Sets the flag on the UI thread to the state at that moment, not at the call, so two changes from two threads
    /// cannot end in the older state.
    /// </summary>
    /// <param name="activity">The activity.</param>
    private void Apply(Activity activity)
    {
        activity.RunOnUiThread(() =>
        {
            bool keepOn;
            lock (_gate)
            {
                keepOn = _keepOn;
            }

            Window? window = activity.Window;
            if (keepOn)
            {
                window?.AddFlags(WindowManagerFlags.KeepScreenOn);
            }
            else
            {
                window?.ClearFlags(WindowManagerFlags.KeepScreenOn);
            }
        });
    }
}
