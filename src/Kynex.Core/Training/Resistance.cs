using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.Training;

/// <summary>A cardio resistance level, as the machine shows it. The level has no unit.</summary>
public sealed record Resistance
{
    private const int MINIMUM_LEVEL = 1;

    private const int MAXIMUM_LEVEL = 1000;

    private Resistance(int level)
    {
        Level = level;
    }

    /// <summary>Gets the resistance level.</summary>
    public int Level { get; }

    /// <summary>Creates a resistance from a level.</summary>
    /// <param name="level">The level, from 1 to 1000.</param>
    /// <param name="resistance">The resistance, or null when the value is not valid.</param>
    /// <returns>True when the value is valid.</returns>
    public static bool TryFromLevel(int level, [NotNullWhen(true)] out Resistance? resistance)
    {
        resistance = level is >= MINIMUM_LEVEL and <= MAXIMUM_LEVEL ? new Resistance(level) : null;
        return resistance is not null;
    }
}
