using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.Training;

/// <summary>A cardio distance. Kynex stores it in whole metres and converts only for display.</summary>
public sealed record Distance
{
    private const int MINIMUM_METRES = 1;

    private const int MAXIMUM_METRES = 1_000_000;

    private const decimal METRES_PER_KILOMETRE = 1000m;

    private Distance(int metres)
    {
        Metres = metres;
    }

    /// <summary>Gets the distance in whole metres.</summary>
    public int Metres { get; }

    /// <summary>Gets the distance in kilometres.</summary>
    public decimal Kilometres => Metres / METRES_PER_KILOMETRE;

    /// <summary>Creates a distance from metres.</summary>
    /// <param name="metres">The distance, from 1 to 1,000,000 metres.</param>
    /// <param name="distance">The distance, or null when the value is not valid.</param>
    /// <returns>True when the value is valid.</returns>
    public static bool TryFromMetres(int metres, [NotNullWhen(true)] out Distance? distance)
    {
        distance = metres is >= MINIMUM_METRES and <= MAXIMUM_METRES ? new Distance(metres) : null;
        return distance is not null;
    }
}
