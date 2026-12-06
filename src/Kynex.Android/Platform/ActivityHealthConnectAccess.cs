using System;
using System.Linq;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Health.Connect;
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
    private TaskCompletionSource<HealthPermissionAnswer>? _pending;

    /// <summary>Attaches the activity that shows.</summary>
    /// <param name="activity">The activity.</param>
    public void Attach(Activity activity)
    {
        _activity = new WeakReference<Activity>(activity);
    }

    /// <inheritdoc/>
    public Task<HealthPermissionAnswer> RequestAsync()
    {
        if (Activity() is not { } activity)
        {
            return Task.FromResult(HealthPermissionAnswer.Denied);
        }

        _ = _pending?.TrySetResult(HealthPermissionAnswer.Denied);
        TaskCompletionSource<HealthPermissionAnswer> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending = pending;
        activity.RequestPermissions(HealthConnectPermissions.Requested, REQUEST_CODE);
        return pending.Task;
    }

    /// <inheritdoc/>
    public void OpenSettings()
    {
        if (Activity() is not { } activity)
        {
            return;
        }

        using Intent intent = new(HealthConnectManager.ActionManageHealthPermissions);
        _ = intent.PutExtra(Intent.ExtraPackageName, activity.PackageName);
        try
        {
            activity.StartActivity(intent);
        }
        catch (ActivityNotFoundException)
        {
            // Health Connect is part of Android 14 and later, so this does not occur on a supported phone. The line on
            // Home keeps its text and its action.
        }
    }

    /// <summary>Reports that the user answered the request. The caller then starts a sync.</summary>
    public void Answered()
    {
        _ = _pending?.TrySetResult(Answer());
        _pending = null;
    }

    /// <summary>
    /// Reads the answer after the request. Android does not show the request of a permission again when the user denied
    /// it twice. It then gives no rationale for that permission, so a missing permission with no rationale gives
    /// <see cref="HealthPermissionAnswer.NoPrompt"/>.
    /// </summary>
    /// <returns>The answer.</returns>
    private HealthPermissionAnswer Answer()
    {
        if (Activity() is not { } activity)
        {
            return HealthPermissionAnswer.Denied;
        }

        string[] missing = [.. HealthConnectPermissions.Requested.Where(permission => activity.CheckSelfPermission(permission) != Permission.Granted)];
        bool noPrompt = missing.Any(permission => !activity.ShouldShowRequestPermissionRationale(permission));
        return (missing.Length == 0, noPrompt) switch
        {
            (true, _) => HealthPermissionAnswer.Granted,
            (false, true) => HealthPermissionAnswer.NoPrompt,
            (false, false) => HealthPermissionAnswer.Denied,
        };
    }

    private Activity? Activity()
    {
        return _activity is not null && _activity.TryGetTarget(out Activity? activity) ? activity : null;
    }
}
