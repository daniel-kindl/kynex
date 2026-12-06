using System.Collections.Generic;

namespace Kynex.Core.Progress;

/// <summary>The muscle groups that an exercise trains.</summary>
/// <param name="Primary">The primary groups. They share the lifted volume equally (STR-001 step 1).</param>
/// <param name="Secondary">The secondary groups. They get no share.</param>
public sealed record MuscleTargets(IReadOnlyList<MuscleGroup> Primary, IReadOnlyList<MuscleGroup> Secondary)
{
    /// <summary>Gets the targets of an exercise that lists no muscle group, such as a custom exercise.</summary>
    public static MuscleTargets None { get; } = new([], []);
}
