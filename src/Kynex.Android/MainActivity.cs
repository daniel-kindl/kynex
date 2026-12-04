using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Avalonia.Android;
using Kynex.Android.Smoke;

namespace Kynex.Android;

/// <summary>Hosts the Avalonia view and runs the smoke checks once per process.</summary>
[Activity(
    Name = "dev.danielkindl.kynex.MainActivity",
    Label = "@string/app_name",
    Theme = "@style/KynexTheme.NoActionBar",
    MainLauncher = true,
    Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public sealed class MainActivity : AvaloniaMainActivity
{
    private const int DEVICE_PERMISSIONS_REQUEST = 1;
    private const int HEALTH_PERMISSIONS_REQUEST = 2;

    /// <summary>Intent extra that starts the app without the harness, to measure cold start.</summary>
    private const string MEASURE_ONLY_EXTRA = "measure_only";

    private static readonly string[] s_devicePermissions =
    [
        Manifest.Permission.PostNotifications,
        Manifest.Permission.BluetoothScan,
        Manifest.Permission.BluetoothConnect,
    ];

    private static readonly string[] s_healthPermissions =
    [
        "android.permission.health.READ_HEART_RATE",
        "android.permission.health.WRITE_HEART_RATE",
    ];

    private static bool s_started;
    private readonly TaskCompletionSource _devicePermissions = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<bool> _healthPermissions = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Reports the permission results to the running smoke checks.</summary>
    /// <param name="requestCode">The request code of the permission request.</param>
    /// <param name="permissions">The requested permissions.</param>
    /// <param name="grantResults">The result for each requested permission.</param>
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == DEVICE_PERMISSIONS_REQUEST)
        {
            _ = ReportPermission(SmokeChecks.PERMISSION_NOTIFICATIONS, permissions, grantResults, Manifest.Permission.PostNotifications);
            _ = ReportPermission(SmokeChecks.PERMISSION_BLUETOOTH, permissions, grantResults, Manifest.Permission.BluetoothScan, Manifest.Permission.BluetoothConnect);
            _ = _devicePermissions.TrySetResult();
        }
        else if (requestCode == HEALTH_PERMISSIONS_REQUEST)
        {
            _ = _healthPermissions.TrySetResult(ReportPermission(SmokeChecks.PERMISSION_HEALTH, permissions, grantResults, s_healthPermissions));
        }
    }

    /// <summary>Starts the smoke checks, unless the intent asks only for a cold start.</summary>
    /// <param name="savedInstanceState">The saved state, if any.</param>
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (s_started || Intent?.GetBooleanExtra(MEASURE_ONLY_EXTRA, defaultValue: false) == true)
        {
            return;
        }

        s_started = true;
        SmokeReport.Pass(SmokeChecks.LAUNCH_ACTIVITY, string.Create(CultureInfo.InvariantCulture, $"sdk={(int)Build.VERSION.SdkInt}"));
        _ = RunAsync();
    }

    private static bool ReportPermission(string check, string[] permissions, Permission[] grantResults, params string[] required)
    {
        string[] denied = [.. required.Where(permission =>
        {
            int index = Array.IndexOf(permissions, permission);
            return index < 0 || grantResults[index] != Permission.Granted;
        })];
        if (denied.Length == 0)
        {
            SmokeReport.Pass(check, "granted");
            return true;
        }

        SmokeReport.Fail(check, $"denied: {string.Join(',', denied.Select(ShortName))}");
        return false;
    }

    private static string ShortName(string permission)
    {
        return permission[(permission.LastIndexOf('.', StringComparison.Ordinal) + 1)..];
    }

    private async Task RunAsync()
    {
        try
        {
            RequestPermissions(s_devicePermissions, DEVICE_PERMISSIONS_REQUEST);
            await _devicePermissions.Task.ConfigureAwait(true);
            RequestPermissions(s_healthPermissions, HEALTH_PERMISSIONS_REQUEST);
            bool healthGranted = await _healthPermissions.Task.ConfigureAwait(true);

            using (Intent start = new(this, typeof(SmokeService)))
            {
                _ = StartForegroundService(start);
            }

            await SmokeRun.ServiceChecksCompleted.Task.ConfigureAwait(true);
            await new HealthConnectProbe(this).RunAsync(healthGranted).ConfigureAwait(true);

            using (Intent stop = new(this, typeof(SmokeService)))
            {
                _ = StopService(stop);
            }

            await CheckServiceStoppedAsync().ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is Java.Lang.Exception or InvalidOperationException or TimeoutException)
        {
            SmokeReport.Fail(SmokeChecks.HARNESS, exception.GetType().Name);
        }
        finally
        {
            SmokeReport.Done();
        }
    }

    private async Task CheckServiceStoppedAsync()
    {
        bool destroyed;
        try
        {
            await SmokeRun.ServiceDestroyed.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(true);
            destroyed = true;
        }
        catch (TimeoutException)
        {
            destroyed = false;
        }

        NotificationManager manager = (NotificationManager)GetSystemService(NotificationService)!;
        bool notificationGone = manager.GetActiveNotifications()?.All(active => active.Id != SmokeRun.NOTIFICATION_ID) ?? true;
        if (destroyed && notificationGone)
        {
            SmokeReport.Pass(SmokeChecks.SERVICE_STOP, "service destroyed; notification removed");
        }
        else
        {
            SmokeReport.Fail(SmokeChecks.SERVICE_STOP, $"destroyed={destroyed} notificationRemoved={notificationGone}");
        }
    }
}
