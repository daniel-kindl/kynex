using System;

namespace Kynex.Core.Training;

/// <summary>The values of one cardio block. A value that the user did not give stays null. It is never zero.</summary>
public sealed record CardioEntry
{
    /// <summary>Initializes a new instance of the <see cref="CardioEntry"/> class.</summary>
    /// <param name="type">The kind of cardio.</param>
    /// <param name="distance">The distance, or null when absent.</param>
    /// <param name="resistance">The resistance level, or null when absent.</param>
    public CardioEntry(CardioType type, Distance? distance, Resistance? resistance)
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "The cardio type is not defined.");
        }

        Type = type;
        Distance = distance;
        Resistance = resistance;
    }

    /// <summary>Gets the kind of cardio.</summary>
    public CardioType Type { get; }

    /// <summary>Gets the distance, or null when absent.</summary>
    public Distance? Distance { get; }

    /// <summary>Gets the resistance level, or null when absent.</summary>
    public Resistance? Resistance { get; }
}
