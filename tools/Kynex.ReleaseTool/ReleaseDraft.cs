namespace Kynex.ReleaseTool;

/// <summary>A signed release before the workflow publishes it.</summary>
/// <param name="Folder">The folder with the signed APK and no other file.</param>
/// <param name="Version">The version, with no "v".</param>
/// <param name="VersionCode">The Android version code.</param>
/// <param name="Notes">The release notes.</param>
internal sealed record ReleaseDraft(string Folder, string Version, long VersionCode, string Notes);
