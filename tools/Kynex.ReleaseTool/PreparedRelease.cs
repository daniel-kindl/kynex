namespace Kynex.ReleaseTool;

/// <summary>A prepared release: the new version and the new text of the changed files.</summary>
/// <param name="Version">The new version.</param>
/// <param name="VersionCode">The new Android version code.</param>
/// <param name="PreviousTag">The tag of the previous release, or null when there is none.</param>
/// <param name="Notes">The release notes: the Unreleased entries of the changelog.</param>
/// <param name="Csproj">The new text of the Android project file.</param>
/// <param name="Changelog">The new text of CHANGELOG.md.</param>
internal sealed record PreparedRelease(AppVersion Version, long VersionCode, string? PreviousTag, string Notes, string Csproj, string Changelog);
