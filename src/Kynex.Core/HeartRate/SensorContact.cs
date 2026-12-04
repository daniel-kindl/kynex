namespace Kynex.Core.HeartRate;

/// <summary>The skin-contact status that a heart rate sensor reports.</summary>
public enum SensorContact
{
    /// <summary>The sensor does not report contact.</summary>
    NotSupported = 0,

    /// <summary>The sensor reports no skin contact.</summary>
    NotDetected = 1,

    /// <summary>The sensor reports skin contact.</summary>
    Detected = 2,
}
