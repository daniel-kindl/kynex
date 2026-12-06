using System;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Kynex.App;

namespace Kynex.Android.Platform;

/// <summary>
/// Asks for the Health Connect permissions of the sync through <see cref="HealthPermissionActivity"/>, in a task of its own.
/// Health Connect shows its own permission screen. Without an activity, the request completes at once and changes nothing. Before a request, the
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
        if (!HealthPermissionRule.ShowsRequest(ReadStates(activity)))
        {
            return Task.FromResult(HealthPermissionAnswer.NoPrompt);
        }

        _ = _pending?.TrySetResult(HealthPermissionAnswer.Denied);
        TaskCompletionSource<HealthPermissionAnswer> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending = pending;
        StartRequest(activity);
        return pending.Task;
    }

    /// <inheritdoc/>
    public bool OpenSettings()
    {
        if (Activity() is not { } activity)
        {
            return false;
        }

        // The settings open in the task of Health Connect, so they never stay in the Kynex task (issue #71).
        using Intent intent = new(HEALTH_HOME_SETTINGS);
        _ = intent.AddFlags(ActivityFlags.NewTask);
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

    /// <summary>Reads the answer after the request: granted, denied or no rationale, never no prompt (issue #72).</summary>
    /// <returns>The answer.</returns>
    private HealthPermissionAnswer Answer()
    {
        return Activity() is { } activity
            ? HealthPermissionRule.AnswerAfterRequest(ReadStates(activity))
            : HealthPermissionAnswer.Denied;
    }

    /// <summary>
    /// Reads each permission with its record, and saves the record that <see cref="HealthPermissionRule.Record"/> gives.
    /// The access reads before and after each request, so a deny that removes the rationale finds it in the record.
    /// </summary>
    /// <param name="activity">The activity.</param>
    /// <returns>The state of each permission of the sync, with the record from before this read.</returns>
    private static HealthPermissionState[] ReadStates(Activity activity)
    {
        using ISharedPreferences? preferences = activity.GetSharedPreferences(PREFERENCES, FileCreationMode.Private);
        using ISharedPreferencesEditor? editor = preferences?.Edit();
        HealthPermissionState[] states = new HealthPermissionState[HealthConnectPermissions.Requested.Length];
        for (int index = 0; index < states.Length; index++)
        {
            string permission = HealthConnectPermissions.Requested[index];
            HealthPermissionState state = new(
                activity.CheckSelfPermission(permission) == Permission.Granted,
                activity.ShouldShowRequestPermissionRationale(permission),
                preferences?.GetBoolean(RATIONALE_BEFORE + permission, defValue: false) == true);
            _ = editor?.PutBoolean(RATIONALE_BEFORE + permission, HealthPermissionRule.Record(state));
            states[index] = state;
        }

        editor?.Apply();
        return states;
    }

    /// <summary>
    /// Reports that the user came back to the app. A request that still waits then got no answer: the user left it, or
    /// Android ended the request activity with the process. The request ends with the answer that the permission states
    /// give, as for a closed request, so the user can ask again (issue #71).
    /// </summary>
    public void Returned()
    {
        if (_pending is not null)
        {
            Answered();
        }
    }

    /// <summary>
    /// Starts the request in a task of its own, so it never stays in the task of the launcher (issue #71). The start
    /// clears an old request task, so the new request activity gets the answer.
    /// </summary>
    /// <param name="activity">The activity that shows.</param>
    private static void StartRequest(Activity activity)
    {
        using Intent intent = new(activity, typeof(HealthPermissionActivity));
        _ = intent.AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTask);
        activity.StartActivity(intent);
    }

    private Activity? Activity()
    {
        return _activity is not null && _activity.TryGetTarget(out Activity? activity) ? activity : null;
    }
}
