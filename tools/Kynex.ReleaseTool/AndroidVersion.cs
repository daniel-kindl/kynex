namespace Kynex.ReleaseTool;

/// <summary>The version of the Android project.</summary>
/// <param name="DisplayVersion">The ApplicationDisplayVersion, the version that the user sees.</param>
/// <param name="VersionCode">The ApplicationVersion, the Android version code.</param>
internal sealed record AndroidVersion(string DisplayVersion, long VersionCode);
