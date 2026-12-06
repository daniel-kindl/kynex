using System.Collections.Generic;

namespace Kynex.Core.Progress;

/// <summary>The lifted volume of completed working sets in kg x reps, in total and for each primary muscle group (STR-001).</summary>
/// <param name="Total">The volume of all sets.</param>
/// <param name="ByMuscle">The share of each primary muscle group that got a share.</param>
/// <param name="Unassigned">The volume of exercises that list no muscle group.</param>
public sealed record StrengthVolume(decimal Total, IReadOnlyDictionary<MuscleGroup, decimal> ByMuscle, decimal Unassigned)
{
    /// <summary>Gets the share of a muscle group.</summary>
    /// <param name="group">The muscle group.</param>
    /// <returns>The share in kg x reps, or 0 when the group got no share.</returns>
    public decimal ShareOf(MuscleGroup group)
    {
        return ByMuscle.GetValueOrDefault(group);
    }
}
