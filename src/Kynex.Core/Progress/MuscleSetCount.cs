namespace Kynex.Core.Progress;

/// <summary>The number of working sets of one muscle group in a week.</summary>
/// <param name="Muscle">The muscle group, as the exercise catalog names it.</param>
/// <param name="Sets">The number of sets.</param>
public sealed record MuscleSetCount(string Muscle, int Sets);
