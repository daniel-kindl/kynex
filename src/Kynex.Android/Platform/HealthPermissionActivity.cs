using Android.App;
using Android.Content.PM;
using Android.OS;

namespace Kynex.Android.Platform;

/// <summary>
/// Asks for the Health Connect permissions of the sync in a task of its own (issue #71). Android puts a permission
/// request, and the privacy screen that Health Connect opens from it, in the task of the activity that asks. In the task
/// of the launcher they stayed after a process end, and after a force-stop they became its root. This activity has no
/// view, is not in the recent apps, reports the answer and closes, so Android shows the Kynex task again.
/// </summary>
[Activity(
    Name = "dev.danielkindl.kynex.HealthPermissionActivity",
    Theme = "@android:style/Theme.Translucent.NoTitleBar",
    Exported = false,
    TaskAffinity = ":health",
    ExcludeFromRecents = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.FontScale)]
public sealed class HealthPermissionActivity : Activity
{
    private bool _asked;

    /// <summary>Reports the answer to the Health Connect access and closes.</summary>
    /// <param name="requestCode">The request code of the permission request.</param>
    /// <param name="permissions">The requested permissions.</param>
    /// <param name="grantResults">The result for each requested permission.</param>
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        _ = HealthConnectHost.Answered(requestCode);
        Finish();
    }

    /// <summary>Asks for the permissions once. After a process end, Android delivers the answer to the new instance.</summary>
    /// <param name="savedInstanceState">The saved state, if any.</param>
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (savedInstanceState is null)
        {
            _asked = true;
            RequestPermissions(HealthConnectPermissions.Requested, ActivityHealthConnectAccess.REQUEST_CODE);
        }
    }

    /// <summary>Closes an instance that Android restored with no request above it, so no empty screen stays.</summary>
    protected override void OnResume()
    {
        base.OnResume();
        if (!_asked)
        {
            Finish();
        }
    }
}
