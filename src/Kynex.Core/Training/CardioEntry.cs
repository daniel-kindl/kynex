using System;

namespace Kynex.Core.Training;

/// <summary>
/// The values of one cardio block: its type, and an optional distance, resistance and heart rate summary. A value that
/// the user did not give stays null. It is never zero.
/// </summary>
public sealed record CardioEntry
{
    /// <summary>Initializes a new instance of the <see cref="CardioEntry"/> class.</summary>
    /// <param name="type">The kind of cardio.</param>
    /// <param name="distance">The distance, or null when absent.</param>
    /// <param name="resistance">The resistance level, or null when absent.</param>
    public CardioEntry(CardioType type, Distance? distance, Resistance? resistance)
        : this(type, distance, resistance, averageHeartRate: null, peakHeartRate: null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="CardioEntry"/> class with an optional heart rate summary.</summary>
    /// <param name="type">The kind of cardio.</param>
    /// <param name="distance">The distance, or null when absent.</param>
    /// <param name="resistance">The resistance level, or null when absent.</param>
    /// <param name="averageHeartRate">The average heart rate, or null when absent.</param>
    /// <param name="peakHeartRate">The peak heart rate, or null when absent.</param>
    public CardioEntry(CardioType type, Distance? distance, Resistance? resistance, HeartRateBpm? averageHeartRate, HeartRateBpm? peakHeartRate)
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "The cardio type is not defined.");
        }

        Type = type;
        Distance = distance;
        Resistance = resistance;
        AverageHeartRate = averageHeartRate;
        PeakHeartRate = peakHeartRate;
    }

    /// <summary>Gets the kind of cardio.</summary>
    public CardioType Type { get; }

    /// <summary>Gets the distance, or null when absent.</summary>
    public Distance? Distance { get; }

    /// <summary>Gets the resistance level, or null when absent.</summary>
    public Resistance? Resistance { get; }

    /// <summary>Gets the average heart rate that the user entered, or null when absent.</summary>
    public HeartRateBpm? AverageHeartRate { get; }

    /// <summary>Gets the peak heart rate that the user entered, or null when absent.</summary>
    public HeartRateBpm? PeakHeartRate { get; }
}
