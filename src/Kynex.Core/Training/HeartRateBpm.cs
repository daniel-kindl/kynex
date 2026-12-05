using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.Training;

/// <summary>A heart rate in whole beats per minute, as the user enters it for a cardio activity. It needs no sensor.</summary>
public sealed record HeartRateBpm
{
    private const int MINIMUM = 20;

    private const int MAXIMUM = 300;

    private HeartRateBpm(int beatsPerMinute)
    {
        BeatsPerMinute = beatsPerMinute;
    }

    /// <summary>Gets the heart rate in beats per minute.</summary>
    public int BeatsPerMinute { get; }

    /// <summary>Creates a heart rate from beats per minute.</summary>
    /// <param name="beatsPerMinute">The heart rate, from 20 to 300.</param>
    /// <param name="heartRate">The heart rate, or null when the value is not valid.</param>
    /// <returns>True when the value is valid.</returns>
    public static bool TryFromBeatsPerMinute(int beatsPerMinute, [NotNullWhen(true)] out HeartRateBpm? heartRate)
    {
        heartRate = beatsPerMinute is >= MINIMUM and <= MAXIMUM ? new HeartRateBpm(beatsPerMinute) : null;
        return heartRate is not null;
    }
}
