namespace Kynex.Core.Progress;

/// <summary>What the cardio page shows for each workout. The cardio type sets which ones it has.</summary>
public enum CardioMetric
{
    /// <summary>The active time for one kilometre in seconds. Less is better.</summary>
    Pace = 0,

    /// <summary>The distance in metres.</summary>
    Distance = 1,

    /// <summary>The active time in seconds.</summary>
    Time = 2,

    /// <summary>The time-weighted average of the sensor in bpm. It has no best value.</summary>
    HeartRate = 3,
}
