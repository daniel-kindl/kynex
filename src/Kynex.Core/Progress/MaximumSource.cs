namespace Kynex.Core.Progress;

/// <summary>Where the maximum heart rate of the zones comes from (P-002).</summary>
public enum MaximumSource
{
    /// <summary>The user gave no age and no maximum. The zones are not configured.</summary>
    None = 0,

    /// <summary>The rough estimate 220 - age. It is not a medical threshold.</summary>
    AgeEstimate = 1,

    /// <summary>The maximum that the user entered.</summary>
    Entered = 2,
}
