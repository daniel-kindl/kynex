namespace Kynex.Core.HeartRate;

/// <summary>Whether the phone can use a BLE heart rate sensor now.</summary>
public enum HeartRateAvailability
{
    /// <summary>Bluetooth is on and the user granted the permissions.</summary>
    Available = 0,

    /// <summary>The user did not grant the Bluetooth permissions.</summary>
    PermissionDenied = 1,

    /// <summary>Bluetooth is off or the phone has no Bluetooth LE.</summary>
    BluetoothOff = 2,
}
