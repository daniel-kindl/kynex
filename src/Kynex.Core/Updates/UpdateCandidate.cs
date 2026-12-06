namespace Kynex.Core.Updates;

/// <summary>
/// A release that Kynex can offer: its verified manifest and its APK asset. An offer is not an authorization to install.
/// The installer checks the APK, the signer and a fresh ledger again (invariant 13).
/// </summary>
/// <param name="Manifest">The verified manifest.</param>
/// <param name="Apk">The APK asset.</param>
public sealed record UpdateCandidate(UpdateManifest Manifest, ReleaseAsset Apk)
{
    /// <summary>Gets the release notes as plain text, after <see cref="ReleaseNotes.Clean"/>. They are not signed.</summary>
    public string Notes { get; init; } = string.Empty;
}
