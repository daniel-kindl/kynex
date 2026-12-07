namespace Kynex.ReleaseTool;

/// <summary>The values that the owner gives for a release, and the sequence of its manifest.</summary>
/// <param name="Version">The version, with no "v".</param>
/// <param name="VersionCode">The Android version code.</param>
/// <param name="Sequence">The metadata sequence.</param>
internal sealed record ReleaseInput(string Version, long VersionCode, long Sequence);
