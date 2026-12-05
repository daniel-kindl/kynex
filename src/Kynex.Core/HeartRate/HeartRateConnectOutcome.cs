namespace Kynex.Core.HeartRate;

/// <summary>The outcome of one connect attempt.</summary>
public enum HeartRateConnectOutcome
{
    /// <summary>The sensor connected and Kynex subscribed to its measurements.</summary>
    Connected = 0,

    /// <summary>The attempt failed.</summary>
    Failed = 1,
}
