using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>
/// The online part of an update check: it lists the releases, reads the revocation ledger and selects the newest release
/// that passes every rule (UPD-001 steps 1 to 4). It reads the live ledger first. Only when no live ledger exists does it
/// read the ledger asset of the newest stable release. With no authentic ledger, or with a replayed or conflicting one, it
/// offers no release. A transient failure stops the discovery, so that it never offers an older release in place of a
/// newer one that it could not read.
/// </summary>
/// <param name="trust">The pinned trust anchor.</param>
/// <param name="source">The release source.</param>
/// <param name="verifier">The signature verifier.</param>
/// <param name="listener">The receiver of the diagnostic events.</param>
internal sealed class ReleaseDiscovery(UpdateTrust trust, IReleaseSource source, IMetadataSignatureVerifier verifier, IUpdateCheckListener listener)
{
    private const int MAX_MANIFEST_READS = 5;
    private const int MAX_SIGNATURE_BYTES = 1024;

    /// <summary>Runs the discovery.</summary>
    /// <param name="state">The stored state.</param>
    /// <param name="installed">The installed app and the device.</param>
    /// <param name="now">The current instant.</param>
    /// <param name="cancellationToken">Cancels the discovery.</param>
    /// <returns>The new state and status, or the failure.</returns>
    public async Task<Discovery> DiscoverAsync(UpdateState state, InstalledRelease installed, DateTimeOffset now, CancellationToken cancellationToken)
    {
        SourceResult<ReleaseList> list = await source.ListReleasesAsync(state.ReleaseList, cancellationToken).ConfigureAwait(false);
        if (list.Value is null)
        {
            return Discovery.Failed(list.Failure, list.RetryAfter);
        }

        ReleaseCatalogResult catalog = ReleaseCatalog.Read(list.Value.Releases, trust);
        foreach (RejectedRelease rejected in catalog.Rejected)
        {
            listener.OnReleaseRejected(rejected);
        }

        RevocationTracker tracker = new(CachedStatus.TrustedLedger(state, trust, verifier), trust, verifier, now);
        LedgerRead ledger = await ReadLedgerAsync(state, catalog, tracker, cancellationToken).ConfigureAwait(false);
        if (ledger.Failure is { } ledgerFailure)
        {
            return ledgerFailure;
        }

        Selection selection = await SelectAsync(catalog, installed, state.TrustedManifest, tracker, cancellationToken).ConfigureAwait(false);
        if (selection.Failure is { } selectionFailure)
        {
            return selectionFailure;
        }

        UpdateCandidate? offer = tracker.State is RevocationState.Rejected or RevocationState.Missing ? null : selection.Offer;
        UpdateState next = state with
        {
            TrustedManifest = selection.TrustedManifest,
            TrustedLedger = tracker.Effective?.Envelope ?? state.TrustedLedger,
            TrustedLedgerSequence = tracker.Effective?.Sequence ?? state.TrustedLedgerSequence,
            LiveLedger = ledger.LiveLedger,
            LiveLedgerEntityTag = ledger.EntityTag,
            ReleaseList = list.Status == SourceStatus.Fetched ? list.Value.Cache : state.ReleaseList,
            Candidate = offer is null ? null : selection.Cached,
        };
        UpdateStatus status = new()
        {
            Outcome = UpdateCheckOutcome.Completed,
            Candidate = offer,
            Revocation = tracker.State,
            Ledger = tracker.Effective,
            LedgerSequence = tracker.Effective?.Sequence,
            InstalledRevoked = tracker.Effective?.IsRevoked(installed.Version, installed.ApkSha256) == true,
        };
        return new Discovery(next, status, RetryCategory.None, RetryAfter: null);
    }

    private async Task<LedgerRead> ReadLedgerAsync(UpdateState state, ReleaseCatalogResult catalog, RevocationTracker tracker, CancellationToken cancellationToken)
    {
        string? entityTag = state.LiveLedger.IsEmpty ? null : state.LiveLedgerEntityTag;
        SourceResult<byte[]> live = await source.GetLiveLedgerAsync(entityTag, cancellationToken).ConfigureAwait(false);
        return live.Status switch
        {
            SourceStatus.Fetched => Observe(tracker, LedgerSource.Live, live.Value, live.EntityTag),
            SourceStatus.NotModified => Observe(tracker, LedgerSource.Live, state.LiveLedger, entityTag),
            SourceStatus.NotFound => new LedgerRead(ReadOnlyMemory<byte>.Empty, EntityTag: null, await ReadReleaseLedgerAsync(catalog, tracker, cancellationToken).ConfigureAwait(false)),
            SourceStatus.Failed => Failed(live),
            _ => Failed(live),
        };
    }

    private static LedgerRead Failed(SourceResult<byte[]> live)
    {
        return new LedgerRead(ReadOnlyMemory<byte>.Empty, EntityTag: null, Discovery.Failed(live.Failure, live.RetryAfter));
    }

    private LedgerRead Observe(RevocationTracker tracker, LedgerSource ledgerSource, ReadOnlyMemory<byte> envelope, string? entityTag)
    {
        listener.OnLedgerObserved(tracker.Observe(ledgerSource, envelope.Span));
        return new LedgerRead(envelope, entityTag, Failure: null);
    }

    private async Task<Discovery?> ReadReleaseLedgerAsync(ReleaseCatalogResult catalog, RevocationTracker tracker, CancellationToken cancellationToken)
    {
        if (catalog.Candidates.Count == 0)
        {
            return null;
        }

        SourceResult<byte[]> asset = await source.GetAssetAsync(catalog.Candidates[0].Ledger, RevocationLedger.MaxBytes, cancellationToken).ConfigureAwait(false);
        if (asset.Value is not null)
        {
            _ = Observe(tracker, LedgerSource.Release, asset.Value, entityTag: null);
        }

        return asset.Status == SourceStatus.Failed ? Discovery.Failed(asset.Failure, asset.RetryAfter) : null;
    }

    private async Task<Selection> SelectAsync(
        ReleaseCatalogResult catalog,
        InstalledRelease installed,
        TrustedManifest? trusted,
        RevocationTracker tracker,
        CancellationToken cancellationToken)
    {
        int reads = 0;
        foreach (StableRelease candidate in catalog.Candidates)
        {
            if (candidate.Version <= installed.Version || reads == MAX_MANIFEST_READS)
            {
                break;
            }

            if (tracker.Effective?.IsRevoked(candidate.Version, apkSha256: null) == true)
            {
                listener.OnReleaseRejected(new RejectedRelease(candidate.Release.Tag, ReleaseRejection.Revoked));
                continue;
            }

            reads++;
            ManifestRead read = await ReadManifestAsync(candidate, cancellationToken).ConfigureAwait(false);
            if (read.Failure is not null)
            {
                return new Selection(Offer: null, Cached: null, trusted, read.Failure);
            }

            ReleaseVerdict verdict = ReleaseCatalog.Evaluate(candidate, read.Manifest!, new ReleaseContext(installed, trusted, tracker.Effective));
            if (verdict.Manifest is not null && verdict.Rejection is null or ReleaseRejection.Revoked or ReleaseRejection.NotNewer or ReleaseRejection.Incompatible)
            {
                trusted = TrustedManifest.Advance(trusted, verdict.Manifest);
            }

            if (verdict.Rejection is null)
            {
                string notes = ReleaseNotes.Clean(candidate.Release.Notes);
                return new Selection(new UpdateCandidate(verdict.Manifest!, candidate.Apk) { Notes = notes }, read.Cached! with { Notes = notes }, trusted, Failure: null);
            }

            listener.OnReleaseRejected(new RejectedRelease(candidate.Release.Tag, verdict.Rejection.Value));
        }

        return new Selection(Offer: null, Cached: null, trusted, Failure: null);
    }

    private async Task<ManifestRead> ReadManifestAsync(StableRelease candidate, CancellationToken cancellationToken)
    {
        SourceResult<byte[]> manifest = await source.GetAssetAsync(candidate.Manifest, UpdateManifest.MaxBytes, cancellationToken).ConfigureAwait(false);
        SourceResult<byte[]> signature = manifest.Status == SourceStatus.Fetched
            ? await source.GetAssetAsync(candidate.Signature, MAX_SIGNATURE_BYTES, cancellationToken).ConfigureAwait(false)
            : manifest;
        return (manifest.Value, signature.Value) switch
        {
            _ when signature.Status == SourceStatus.Failed
                => new ManifestRead(Manifest: null, Cached: null, Discovery.Failed(signature.Failure, signature.RetryAfter)),
            ({ } manifestBytes, { } signatureBytes) => new ManifestRead(
                UpdateManifest.Read(manifestBytes, signatureBytes, trust, verifier),
                new CachedCandidate(manifestBytes, signatureBytes),
                Failure: null),
            _ => new ManifestRead(MetadataResult.Rejected<UpdateManifest>(ReleaseRejection.Incomplete), Cached: null, Failure: null),
        };
    }

    private sealed record LedgerRead(ReadOnlyMemory<byte> LiveLedger, string? EntityTag, Discovery? Failure);

    private sealed record ManifestRead(MetadataResult<UpdateManifest>? Manifest, CachedCandidate? Cached, Discovery? Failure);

    private sealed record Selection(UpdateCandidate? Offer, CachedCandidate? Cached, TrustedManifest? TrustedManifest, Discovery? Failure);
}
