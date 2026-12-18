using System.Collections.Generic;

namespace Kynex.Core.Updates;

/// <summary>What Android reads from an APK file.</summary>
/// <param name="PackageName">The application ID.</param>
/// <param name="VersionCode">The version code.</param>
/// <param name="Signers">The SHA-256 of each signing certificate, as hex.</param>
public sealed record ApkFacts(string PackageName, long VersionCode, IReadOnlyList<string> Signers);
