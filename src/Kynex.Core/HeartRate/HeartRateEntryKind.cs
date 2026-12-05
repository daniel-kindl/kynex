namespace Kynex.Core.HeartRate;

/// <summary>The kind of an entry in the heart rate ledger of a session.</summary>
public enum HeartRateEntryKind
{
    /// <summary>A heart rate observation from the active sensor.</summary>
    Sample = 0,

    /// <summary>The active sensor connected, or connected again. Samples can follow.</summary>
    Connected = 1,

    /// <summary>The active sensor disconnected. A gap starts. Kynex never fills it.</summary>
    Disconnected = 2,

    /// <summary>Kynex started an attempt to connect to the active sensor again.</summary>
    Reconnecting = 3,

    /// <summary>The connected sensor sent no sample for 5 seconds. A gap starts. The next sample ends it.</summary>
    Stale = 4,

    /// <summary>The user did not grant the Bluetooth permissions. Kynex cannot record heart rate.</summary>
    PermissionDenied = 5,

    /// <summary>Bluetooth is off or not available. Kynex cannot record heart rate.</summary>
    BluetoothOff = 6,

    /// <summary>The user selected another sensor. The entry names the new sensor. A gap starts.</summary>
    SourceChanged = 7,

    /// <summary>Heart rate recording stopped, for example because the workout ended.</summary>
    Stopped = 8,

    /// <summary>
    /// The recording ended with no stop, for example because the process ended. Kynex writes this entry when the
    /// recording of the open session starts again. The gap runs from the entry before it to this entry. Kynex never
    /// fills it (invariant 5).
    /// </summary>
    Interrupted = 9,
}
