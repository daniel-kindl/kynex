namespace Kynex.Core.HeartRate;

/// <summary>The heart rate state that the UI shows. Only <see cref="Live"/> has a value to show.</summary>
public enum HeartRateStatus
{
    /// <summary>No workout records heart rate.</summary>
    Idle = 0,

    /// <summary>The workout records, but the user has not selected a sensor.</summary>
    NoSensor = 1,

    /// <summary>The user did not grant the Bluetooth permissions.</summary>
    PermissionDenied = 2,

    /// <summary>Bluetooth is off or not available.</summary>
    BluetoothOff = 3,

    /// <summary>Kynex is connecting to the sensor for the first time in this workout.</summary>
    Connecting = 4,

    /// <summary>The sensor is connected and has not sent a value yet.</summary>
    Connected = 5,

    /// <summary>The sensor sent a valid value less than 5 seconds ago.</summary>
    Live = 6,

    /// <summary>The last value had no skin contact or was outside 20 to 300 bpm. Kynex stored it but shows no number.</summary>
    NoContact = 7,

    /// <summary>The connected sensor sent no value for 5 seconds.</summary>
    Stale = 8,

    /// <summary>The sensor disconnected. Kynex tries to connect again.</summary>
    Reconnecting = 9,
}
