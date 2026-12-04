using System;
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

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        if (s_started || Intent?.GetBooleanExtra(MEASURE_ONLY_EXTRA, false) == true)
        {
            return;
        }

        s_started = true;
        SmokeReport.Pass("launch.activity", $"sdk={(int)Build.VERSION.SdkInt}");
        _ = RunAsync();
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == DEVICE_PERMISSIONS_REQUEST)
        {
            ReportPermission("permission.notifications", permissions, grantResults, Manifest.Permission.PostNotifications);
            ReportPermission("permission.bluetooth", permissions, grantResults, Manifest.Permission.BluetoothScan, Manifest.Permission.BluetoothConnect);
            _devicePermissions.TrySetResult();
        }
        else if (requestCode == HEALTH_PERMISSIONS_REQUEST)
        {
            _healthPermissions.TrySetResult(ReportPermission("permission.health", permissions, grantResults, s_healthPermissions));
        }
    }

    private async Task RunAsync()
    {
        try
        {
            RequestPermissions(s_devicePermissions, DEVICE_PERMISSIONS_REQUEST);
            await _devicePermissions.Task;
            RequestPermissions(s_healthPermissions, HEALTH_PERMISSIONS_REQUEST);
            bool healthGranted = await _healthPermissions.Task;

            StartForegroundService(new Intent(this, typeof(SmokeService)));
            await SmokeRun.ServiceChecksCompleted.Task;

            await new HealthConnectProbe(this).RunAsync(healthGranted);

            StopService(new Intent(this, typeof(SmokeService)));
            await CheckServiceStoppedAsync();
        }
        catch (Exception exception)
        {
            SmokeReport.Fail("harness", exception.GetType().Name);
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
            await SmokeRun.ServiceDestroyed.Task.WaitAsync(TimeSpan.FromSeconds(10));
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
            SmokeReport.Pass("service.stop", "service destroyed; notification removed");
        }
        else
        {
            SmokeReport.Fail("service.stop", $"destroyed={destroyed} notificationRemoved={notificationGone}");
        }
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

        SmokeReport.Fail(check, $"denied: {string.Join(',', denied.Select(permission => permission[(permission.LastIndexOf('.') + 1)..]))}");
        return false;
    }
}
