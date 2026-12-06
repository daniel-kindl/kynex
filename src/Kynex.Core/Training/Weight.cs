using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.Training;

/// <summary>
/// A mass, such as a lifted load, an assistance or an added load. Kynex stores it in kilograms, the canonical unit.
/// The display unit does not change the stored value.
/// </summary>
public sealed record Weight
{
    private const decimal MAXIMUM_KILOGRAMS = 1000m;

    /// <summary>The mass of one international pound in kilograms.</summary>
    private const decimal KILOGRAMS_PER_POUND = 0.45359237m;

    private Weight(decimal kilograms)
    {
        Kilograms = kilograms;
    }

    /// <summary>Gets the weight in kilograms, as the user entered it or as the exact conversion from pounds.</summary>
    public decimal Kilograms { get; }

    /// <summary>Gets the weight in pounds.</summary>
    public decimal Pounds => ToPounds(Kilograms);

    /// <summary>
    /// Converts a mass in kilograms to pounds with the exact factor of the international pound. Use it also for a value
    /// that is not one weight, such as a lifted volume in kg x reps.
    /// </summary>
    /// <param name="kilograms">The value in kilograms.</param>
    /// <returns>The value in pounds.</returns>
    public static decimal ToPounds(decimal kilograms)
    {
        return kilograms / KILOGRAMS_PER_POUND;
    }

    /// <summary>Creates a weight from kilograms. A valid weight is from 0 kg to 1000 kg.</summary>
    /// <param name="kilograms">The weight in kilograms.</param>
    /// <param name="weight">The weight, or null when the value is not valid.</param>
    /// <returns>True when the value is valid.</returns>
    public static bool TryFromKilograms(decimal kilograms, [NotNullWhen(true)] out Weight? weight)
    {
        weight = kilograms is >= 0m and <= MAXIMUM_KILOGRAMS ? new Weight(kilograms) : null;
        return weight is not null;
    }

    /// <summary>
    /// Creates a weight from pounds. The conversion is exact, so <see cref="Pounds"/> returns the same value.
    /// </summary>
    /// <param name="pounds">The weight in pounds.</param>
    /// <param name="weight">The weight, or null when the value is not valid.</param>
    /// <returns>True when the value is valid.</returns>
    public static bool TryFromPounds(decimal pounds, [NotNullWhen(true)] out Weight? weight)
    {
        return TryFromKilograms(pounds * KILOGRAMS_PER_POUND, out weight);
    }
}
