namespace Kynex.Core.Updates;

/// <summary>The installed app.</summary>
/// <param name="PackageName">The application ID.</param>
/// <param name="VersionCode">The version code.</param>
/// <param name="Signer">The SHA-256 of its signing certificate, as hex.</param>
public sealed record InstalledApp(string PackageName, long VersionCode, string Signer);
