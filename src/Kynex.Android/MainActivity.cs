using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Android.Views;
using Avalonia.Android;
using Kynex.Android.Platform;
using Kynex.Android.Smoke;
using Kynex.App;

namespace Kynex.Android;

/// <summary>
/// Hosts the workout app. In a smoke build (application ID suffix ".smoke") with the intent extra "smoke", it shows the
/// smoke harness and runs the smoke checks once per process in place of the app (scripts/android-smoke.sh). Another
/// app cannot start the harness in the real app. Health Connect starts this activity through its
/// ViewPermissionUsageActivity alias for the privacy screen. That instance shows only the privacy screen, and Back closes
/// it (issue #71). A launch from the launcher clears the task down to the root activity, so it always shows Home.
/// </summary>
[Activity(
    Name = "dev.danielkindl.kynex.MainActivity",
    Label = "@string/app_name",
    Theme = "@style/KynexTheme.NoActionBar",
    MainLauncher = true,
    Exported = true,
    LaunchMode = LaunchMode.SingleTop,
    ClearTaskOnLaunch = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density | ConfigChanges.FontScale,
    WindowSoftInputMode = SoftInput.AdjustResize)]
public sealed class MainActivity : AvaloniaMainActivity
{
    private const int DEVICE_PERMISSIONS_REQUEST = 1;
    private const int HEALTH_PERMISSIONS_REQUEST = 2;

    /// <summary>Intent extra that starts the smoke harness in place of the app.</summary>
    private const string SMOKE_EXTRA = "smoke";

    /// <summary>The application ID suffix of a smoke build. Only a smoke build runs the harness.</summary>
    private const string SMOKE_SUFFIX = ".smoke";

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
    private WorkoutApp? _app;
    private bool _privacyOnly;

    /// <summary>Reports the permission results to the Bluetooth request of the app or to the running smoke checks.</summary>
    /// <param name="requestCode">The request code of the permission request.</param>
    /// <param name="permissions">The requested permissions.</param>
    /// <param name="grantResults">The result for each requested permission.</param>
    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        if (AppHost.Answered(requestCode))
        {
            return;
        }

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

    /// <summary>Shows the workout app, or the smoke harness when the intent asks for it.</summary>
    /// <param name="savedInstanceState">The saved state, if any.</param>
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        bool smokeBuild = PackageName?.EndsWith(SMOKE_SUFFIX, StringComparison.Ordinal) == true;

        // PERF-001 (scripts/perf-001.sh): only a smoke build runs a benchmark mode.
        string? perf = smokeBuild ? Intent?.GetStringExtra(PerfRun.EXTRA) : null;
        if (smokeBuild && StartHarness(perf))
        {
            return;
        }

        // Android restores the activity at the top of the task after a process end. The privacy screen is never that screen.
        bool privacyOnly = ActivityRequests.IsHealthPrivacy(Intent);
        if (privacyOnly && savedInstanceState is not null)
        {
            Finish();
            return;
        }

        // When the store does not open, show why and what to do in place of a crash on each launch.
        if (StoreRecoveryHost.ShowIfStoreFails(this))
        {
            return;
        }

        AppServices services = AppHost.Services;

        WorkoutApp app = new(services);
        _app = app;
        _privacyOnly = privacyOnly;
        app.SetTextScale(ToFontSize);

        // Health Connect starts the alias in the task of its permission request. That instance shows only the privacy
        // screen and does not take the permission requests of the app from the main instance.
        if (privacyOnly)
        {
            ActivityRequests.LaunchHealthPrivacy(this, app);
        }
        else
        {
            AppHost.Attach(this);
            WatchReady(app, string.Equals(perf, PerfRun.NAVIGATION, StringComparison.Ordinal));
            app.Launch();
        }

        Content = app.CreateView();
        BackRequested += OnBackRequested;
        if (!privacyOnly)
        {
            ActivityRequests.OnIntent(Intent, app);
        }
    }

    /// <summary>Shows the finish question when the Finish action of the workout notification opened the app.</summary>
    /// <param name="intent">The new intent.</param>
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        if (_privacyOnly)
        {
            return;
        }

        ActivityRequests.OnIntent(intent, _app);
    }

    /// <summary>
    /// Checks the reminders and the updates when the app comes to the front. The reminder check sets the alarm for the next
    /// reminder again, so an alarm that the platform lost, or a permission that the user changed in the settings, does not
    /// stay unnoticed. The update checker runs only a check that is due. A Health Connect sync starts too, so a
    /// permission change in the settings shows on Home.
    /// </summary>
    protected override void OnResume()
    {
        base.OnResume();
        if (_app is not null && !_privacyOnly)
        {
            // The main instance asks for the permissions again after another instance or another activity showed.
            AppHost.Attach(this);
            ActivityRequests.OnResumed(_app);

            // The user can change the Health Connect permissions in the settings while the app is in the background.
            AppHost.Services.HealthConnect?.Sync.RequestSync();
        }
    }

    /// <summary>Applies a new OS font setting to the app without a restart (AC-060).</summary>
    /// <param name="newConfig">The new configuration.</param>
    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        _app?.SetTextScale(ToFontSize);
    }

    /// <summary>Stops listening for back.</summary>
    protected override void OnDestroy()
    {
        BackRequested -= OnBackRequested;
        base.OnDestroy();
    }

    /// <summary>Shows the smoke harness in place of the app when the intent asks for the smoke checks or a PERF-001 mode that runs alone.</summary>
    /// <param name="perf">The PERF-001 mode, or null.</param>
    /// <returns>True when the harness shows.</returns>
    private bool StartHarness(string? perf)
    {
        bool smoke = Intent?.GetBooleanExtra(SMOKE_EXTRA, defaultValue: false) == true;
        if (!smoke && !PerfRun.RunsAlone(perf))
        {
            return false;
        }

        Content = new SmokeView { DataContext = new SmokeViewModel() };
        if (smoke)
        {
            StartSmokeChecks();
        }
        else
        {
            PerfRun.Start(perf!);
        }

        return true;
    }

    /// <summary>
    /// Reports the app as fully drawn when Home has its data: the end of the PERF-001 cold start. In the navigation mode
    /// of a smoke build, it then starts the navigation benchmark.
    /// </summary>
    /// <param name="app">The app.</param>
    /// <param name="navigation">True to start the navigation benchmark.</param>
    private void WatchReady(WorkoutApp app, bool navigation)
    {
        app.Ready += (_, _) =>
        {
            ReportFullyDrawn();
            if (navigation)
            {
                PerfRun.StartNavigation(app);
            }
        };
    }

    private void StartSmokeChecks()
    {
        if (s_started)
        {
            return;
        }

        s_started = true;
        SmokeReport.Pass(SmokeChecks.LAUNCH_ACTIVITY, string.Create(CultureInfo.InvariantCulture, $"sdk={(int)Build.VERSION.SdkInt}"));
        ClockProbe.Run();
        _ = RunAsync();
    }

    /// <summary>
    /// Converts a font token in dp to the size for the OS font setting. Android converts sp to pixels with its
    /// non-linear font scale, and Avalonia counts in dp, so the result is divided by the density again.
    /// </summary>
    /// <param name="size">The font token in dp.</param>
    /// <returns>The font size in dp for the OS font setting.</returns>
    /// <exception cref="InvalidOperationException">The display metrics are not available.</exception>
    private double ToFontSize(double size)
    {
        return FontScale.ToFontSize(Resources, size);
    }

    private void OnBackRequested(object? sender, AndroidBackRequestedEventArgs e)
    {
        e.Handled = _app?.HandleBack() == true;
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
