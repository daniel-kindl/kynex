namespace Kynex.ReleaseTool;

/// <summary>The sequence of the next manifest, or why the release cannot be next.</summary>
/// <param name="Sequence">The sequence, or 0 when there is a problem.</param>
/// <param name="Problem">The problem, or None.</param>
internal sealed record NextPlan(long Sequence, ReleaseProblem Problem);
