using System;
using System.Linq;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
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

    /// <summary>
    /// The action of the Health Connect home screen, where the user finds App permissions. The SDK has no constant for it,
    /// because it is a system API. The Health Connect activity for it is exported with no permission on Android 15 and
    /// later. MANAGE_HEALTH_PERMISSIONS needs GRANT_RUNTIME_PERMISSIONS there, which no normal app holds.
    /// </summary>
    private const string HEALTH_HOME_SETTINGS = "android.health.connect.action.HEALTH_HOME_SETTINGS";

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
    public bool OpenSettings()
    {
        if (Activity() is not { } activity)
        {
            return false;
        }

        using Intent intent = new(HEALTH_HOME_SETTINGS);
        try
        {
            activity.StartActivity(intent);
            return true;
        }
        catch (Java.Lang.Exception)
        {
            // ActivityNotFoundException, SecurityException or another refusal of Android. The line on Home then tells
            // the user where to allow the access.
            return false;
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
