namespace Kynex.Core.HeartRate;

/// <summary>The skin-contact status that a heart rate sensor reports.</summary>
public enum SensorContact
{
    /// <summary>The sensor does not report contact.</summary>
    NotSupported,

    /// <summary>The sensor reports no skin contact.</summary>
    NotDetected,

    /// <summary>The sensor reports skin contact.</summary>
    Detected,
}
