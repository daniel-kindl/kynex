namespace Kynex.ReleaseTool;

/// <summary>The prepared release, or why there is no release.</summary>
/// <param name="Release">The prepared release, or null when there is a problem.</param>
/// <param name="Problem">The problem, or None.</param>
internal sealed record PreparePlan(PreparedRelease? Release, ReleaseProblem Problem);
