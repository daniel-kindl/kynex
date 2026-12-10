using System;

namespace Kynex.Core.Updates;

/// <summary>
/// Builds the status from the stored state, with no request (AC-044). Kynex verifies the stored ledger and the stored
/// manifest again, applies the stored revocations and the installed release, and never reports a cached ledger as fresh.
/// With no stored ledger that verifies, it offers no candidate.
/// </summary>
internal static class CachedStatus
{
    /// <summary>Builds the cached status.</summary>
    /// <param name="state">The stored state.</param>
    /// <param name="installed">The installed app and the device.</param>
    /// <param name="now">The current instant.</param>
    /// <param name="outcome">The outcome of the check.</param>
    /// <param name="failure">Why the check failed, or none.</param>
    /// <param name="trust">The pinned trust anchor.</param>
    /// <param name="verifier">The signature verifier.</param>
    /// <returns>The status.</returns>
    public static UpdateStatus Build(
        UpdateState state,
        InstalledRelease installed,
        DateTimeOffset now,
        UpdateCheckOutcome outcome,
        RetryCategory failure,
        UpdateTrust trust,
        IMetadataSignatureVerifier verifier)
    {
        RevocationLedger? ledger = TrustedLedger(state, trust, verifier);
        UpdateCandidate? candidate = null;
        if (ledger is not null
            && state.Candidate is { } cached
            && UpdateManifest.Read(cached.Manifest.Span, cached.Signature.Span, trust, verifier).Value is { } manifest
            && ReleaseCatalog.CheckManifest(manifest, new ReleaseContext(installed, state.TrustedManifest, ledger)) is null)
        {
            candidate = Offer(manifest, trust) with { Notes = cached.Notes };
        }

        return new UpdateStatus
        {
            Outcome = outcome,
            Failure = failure,
            Candidate = candidate,
            Revocation = ledger is null ? RevocationState.Missing : RevocationState.CachedOnly,
            Ledger = ledger,
            LedgerSequence = ledger?.Sequence,
            InstalledRevoked = ledger?.IsRevoked(installed.Version, installed.ApkSha256) == true,
            IsCached = true,
            LastCheckFailed = failure != RetryCategory.None || state.FailureCount > 0,
            NextScheduledCheck = UpdateSchedule.NextScheduledCheck(state, now),
        };
    }

    /// <summary>Reads the stored trusted ledger again.</summary>
    /// <param name="state">The stored state.</param>
    /// <param name="trust">The pinned trust anchor.</param>
    /// <param name="verifier">The signature verifier.</param>
    /// <returns>The ledger, or null when none is stored or it does not verify.</returns>
    public static RevocationLedger? TrustedLedger(UpdateState state, UpdateTrust trust, IMetadataSignatureVerifier verifier)
    {
        return state.TrustedLedger.IsEmpty ? null : RevocationLedger.Read(state.TrustedLedger.Span, trust, verifier).Value;
    }

    private static UpdateCandidate Offer(UpdateManifest manifest, UpdateTrust trust)
    {
        ReleaseAsset apk = new(
            manifest.ApkName,
            manifest.ApkSize,
            IsUploaded: true,
            "sha256:" + manifest.ApkSha256,
            ReleaseCatalog.DownloadUri(trust, manifest.Tag, manifest.ApkName));
        return new UpdateCandidate(manifest, apk);
    }
}
