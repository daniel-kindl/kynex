namespace Kynex.Core.Training;

/// <summary>
/// The units in which Kynex shows and reads values (P-001). A change does not change a stored value, because the
/// store keeps the canonical units. The locale sets the number format apart from the units.
/// </summary>
/// <param name="Weight">The weight unit.</param>
/// <param name="Distance">The distance unit.</param>
public sealed record DisplayUnits(WeightUnit Weight, DistanceUnit Distance)
{
    /// <summary>Gets the units until the user changes them: kilograms and kilometres.</summary>
    public static DisplayUnits Default { get; } = new(WeightUnit.Kilograms, DistanceUnit.Kilometres);
}
