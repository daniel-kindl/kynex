namespace Kynex.Android.Smoke;

/// <summary>
/// The smoke check IDs. scripts/android-smoke.sh lists the same IDs in REQUIRED_CHECKS.
/// Change both together.
/// </summary>
internal static class SmokeChecks
{
    /// <summary>The Avalonia activity starts.</summary>
    public const string LAUNCH_ACTIVITY = "launch.activity";

    /// <summary>The notification permission is granted.</summary>
    public const string PERMISSION_NOTIFICATIONS = "permission.notifications";

    /// <summary>The Bluetooth scan and connect permissions are granted.</summary>
    public const string PERMISSION_BLUETOOTH = "permission.bluetooth";

    /// <summary>The heart rate read and write permissions are granted.</summary>
    public const string PERMISSION_HEALTH = "permission.health";

    /// <summary>The connectedDevice foreground service starts.</summary>
    public const string SERVICE_FOREGROUND = "service.foreground";

    /// <summary>The foreground notification is visible.</summary>
    public const string NOTIFICATION_POSTED = "notification.posted";

    /// <summary>The notification has its three actions.</summary>
    public const string NOTIFICATION_ACTIONS = "notification.actions";

    /// <summary>The service finds a Heart Rate Service advertiser.</summary>
    public const string BLE_SCAN = "ble.scan";

    /// <summary>GATT connects and discovers services.</summary>
    public const string BLE_CONNECT = "ble.connect";

    /// <summary>Heart Rate Measurement notifications are on.</summary>
    public const string BLE_SUBSCRIBE = "ble.subscribe";

    /// <summary>Core decodes enough measurements.</summary>
    public const string BLE_MEASUREMENT = "ble.measurement";

    /// <summary>The framework Health Connect manager is available.</summary>
    public const string HEALTH_CONNECT_AVAILABLE = "healthconnect.available";

    /// <summary>The app removes the synthetic records that earlier runs left.</summary>
    public const string HEALTH_CONNECT_CLEANUP = "healthconnect.cleanup";

    /// <summary>The app writes one synthetic record.</summary>
    public const string HEALTH_CONNECT_INSERT = "healthconnect.insert";

    /// <summary>The app reads its record back.</summary>
    public const string HEALTH_CONNECT_READ = "healthconnect.read";

    /// <summary>The app deletes its record.</summary>
    public const string HEALTH_CONNECT_DELETE = "healthconnect.delete";

    /// <summary>The service stops and removes its notification.</summary>
    public const string SERVICE_STOP = "service.stop";

    /// <summary>The clock of the process counts the time that the device sleeps (CLOCK_BOOTTIME).</summary>
    public const string CLOCK_BOOTTIME = "clock.boottime";

    /// <summary>The harness itself failed.</summary>
    public const string HARNESS = "harness";
}
