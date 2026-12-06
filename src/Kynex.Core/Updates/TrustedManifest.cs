using System;

namespace Kynex.Core.Updates;

/// <summary>
/// The verified manifest with the highest metadata sequence that Kynex has seen (UPD-001 step 3). Each new release has
/// a higher sequence than each older release. A manifest that breaks this order, or that has a lower sequence for the
/// same version, is a rollback.
/// </summary>
/// <param name="Sequence">The metadata sequence.</param>
/// <param name="Version">The release version of that manifest.</param>
/// <param name="Digest">The SHA-256 of that manifest, in lowercase hex.</param>
public sealed record TrustedManifest(long Sequence, ReleaseVersion Version, string Digest)
{
    /// <summary>Returns the trusted manifest after Kynex verified another manifest.</summary>
    /// <param name="trusted">The trusted manifest so far, or null.</param>
    /// <param name="manifest">A verified manifest that passed <see cref="Check"/>.</param>
    /// <returns>The manifest with the higher sequence.</returns>
    public static TrustedManifest Advance(TrustedManifest? trusted, UpdateManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return trusted is not null && trusted.Sequence >= manifest.Sequence
            ? trusted
            : new TrustedManifest(manifest.Sequence, manifest.Version, manifest.Digest);
    }

    /// <summary>Checks a verified manifest against the trusted manifest.</summary>
    /// <param name="trusted">The trusted manifest, or null.</param>
    /// <param name="manifest">The verified manifest.</param>
    /// <returns>Null when the order is kept, else the reason.</returns>
    public static ReleaseRejection? Check(TrustedManifest? trusted, UpdateManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (trusted is null)
        {
            return null;
        }

        int order = manifest.Version.CompareTo(trusted.Version);
        return order switch
        {
            0 when manifest.Sequence < trusted.Sequence => ReleaseRejection.Replayed,
            0 when manifest.Sequence > trusted.Sequence || !string.Equals(manifest.Digest, trusted.Digest, StringComparison.Ordinal) => ReleaseRejection.ConflictingMetadata,
            > 0 when manifest.Sequence <= trusted.Sequence => ReleaseRejection.ConflictingMetadata,
            < 0 when manifest.Sequence >= trusted.Sequence => ReleaseRejection.ConflictingMetadata,
            _ => null,
        };
    }
}
