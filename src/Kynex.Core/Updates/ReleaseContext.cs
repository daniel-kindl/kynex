namespace Kynex.Core.Updates;

/// <summary>What Kynex knows when it evaluates a candidate release.</summary>
/// <param name="Installed">The installed app and the device.</param>
/// <param name="TrustedManifest">The manifest with the highest sequence that Kynex trusted before, or null.</param>
/// <param name="Ledger">The effective revocation ledger, or null when Kynex has none.</param>
internal sealed record ReleaseContext(InstalledRelease Installed, TrustedManifest? TrustedManifest, RevocationLedger? Ledger);
