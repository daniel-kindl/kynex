namespace Kynex.Core.Progress;

/// <summary>Whether the zone times of a workout have values.</summary>
public enum ZoneState
{
    /// <summary>The zone snapshot has no maximum heart rate. The UI shows Not configured.</summary>
    NotConfigured = 0,

    /// <summary>The workout has no covered time. The UI shows Unavailable.</summary>
    Unavailable = 1,

    /// <summary>The zone times have values.</summary>
    Calculated = 2,
}
