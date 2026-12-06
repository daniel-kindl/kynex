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
/// permission screen. Without an activity, the request completes at once and changes nothing. Before a request, the
/// access decides with <see cref="HealthPermissionRule"/> whether Android shows it. It keeps the record of each permission
/// that had a rationale in its private preferences, so the record survives a process end and goes with the app data.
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

    private const string PREFERENCES = "health_connect_access";

    private const string RATIONALE_BEFORE = "rationale_before:";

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

        // A deny removes the rationale, so only the state before the request tells whether Android shows it (issue #72).
        if (!HealthPermissionRule.ShowsRequest(StatesBeforeRequest(activity)))
        {
            return Task.FromResult(HealthPermissionAnswer.NoPrompt);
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

    /// <summary>Reads the answer after the request: granted or denied. It never reads the rationale (issue #72).</summary>
    /// <returns>The answer.</returns>
    private HealthPermissionAnswer Answer()
    {
        return Activity() is { } activity
            ? HealthPermissionRule.AnswerAfterRequest([.. HealthConnectPermissions.Requested.Select(permission => new HealthPermissionState(IsGranted(activity, permission), Rationale: false, RationaleBefore: false))])
            : HealthPermissionAnswer.Denied;
    }

    /// <summary>
    /// Reads each permission before a request. A permission with a rationale now is recorded, so that a later state with
    /// no rationale shows that the user denied it twice.
    /// </summary>
    /// <param name="activity">The activity.</param>
    /// <returns>The state of each permission of the sync.</returns>
    private static HealthPermissionState[] StatesBeforeRequest(Activity activity)
    {
        using ISharedPreferences? preferences = activity.GetSharedPreferences(PREFERENCES, FileCreationMode.Private);
        using ISharedPreferencesEditor? editor = preferences?.Edit();
        HealthPermissionState[] states =
        [
            .. HealthConnectPermissions.Requested.Select(permission => new HealthPermissionState(
                IsGranted(activity, permission),
                activity.ShouldShowRequestPermissionRationale(permission),
                preferences?.GetBoolean(RATIONALE_BEFORE + permission, defValue: false) == true)),
        ];

        foreach ((string permission, HealthPermissionState state) in HealthConnectPermissions.Requested.Zip(states))
        {
            if (state.Rationale && !state.RationaleBefore)
            {
                _ = editor?.PutBoolean(RATIONALE_BEFORE + permission, value: true);
            }
        }

        editor?.Apply();
        return states;
    }

    private static bool IsGranted(Activity activity, string permission)
    {
        return activity.CheckSelfPermission(permission) == Permission.Granted;
    }

    private Activity? Activity()
    {
        return _activity is not null && _activity.TryGetTarget(out Activity? activity) ? activity : null;
    }
}
