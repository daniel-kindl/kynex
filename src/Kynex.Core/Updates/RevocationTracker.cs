using System;
using System.Collections.Generic;

namespace Kynex.Core.Updates;

/// <summary>
/// Keeps the effective revocation ledger during one update check (UPD-001 step 4). It starts from the trusted ledger
/// in the store. A ledger read online replaces it only with a higher sequence, so a replay cannot remove a revocation.
/// The ledger is fresh only when Kynex confirmed it online in this check and it is inside the freshness window. A
/// rejected online ledger makes the check fail closed.
/// </summary>
/// <param name="trusted">The trusted ledger from the store, or null.</param>
/// <param name="trust">The pinned trust anchor.</param>
/// <param name="verifier">The signature verifier.</param>
/// <param name="now">The current instant.</param>
internal sealed class RevocationTracker(RevocationLedger? trusted, UpdateTrust trust, IMetadataSignatureVerifier verifier, DateTimeOffset now)
{
    private static readonly TimeSpan AllowedClockSkew = TimeSpan.FromDays(1);

    private readonly UpdateTrust _trust = trust ?? throw new ArgumentNullException(nameof(trust));
    private readonly IMetadataSignatureVerifier _verifier = verifier ?? throw new ArgumentNullException(nameof(verifier));
    private readonly DateTimeOffset _now = now;
    private readonly List<LedgerObservation> _observations = [];
    private string? _confirmedDigest;
    private bool _rejected;

    /// <summary>Gets the effective ledger, or null when Kynex has none.</summary>
    public RevocationLedger? Effective { get; private set; } = trusted;

    /// <summary>Gets the ledgers that Kynex read online in this check.</summary>
    public IReadOnlyList<LedgerObservation> Observations => _observations;

    /// <summary>Gets the state of the effective ledger.</summary>
    public RevocationState State
    {
        get
        {
            if (_rejected)
            {
                return RevocationState.Rejected;
            }

            if (Effective is null)
            {
                return RevocationState.Missing;
            }

            if (!string.Equals(_confirmedDigest, Effective.Digest, StringComparison.Ordinal))
            {
                return RevocationState.CachedOnly;
            }

            bool inWindow = Effective.IssuedAt >= _now - _trust.RevocationFreshness && Effective.IssuedAt <= _now + AllowedClockSkew;
            return inWindow ? RevocationState.Fresh : RevocationState.Stale;
        }
    }

    /// <summary>Takes a ledger envelope that Kynex read online.</summary>
    /// <param name="source">Where it came from.</param>
    /// <param name="envelope">The envelope bytes.</param>
    /// <returns>What Kynex did with it.</returns>
    public LedgerObservation Observe(LedgerSource source, ReadOnlySpan<byte> envelope)
    {
        MetadataResult<RevocationLedger> read = RevocationLedger.Read(envelope, _trust, _verifier);
        LedgerObservation observation = read.Value is { } ledger
            ? new LedgerObservation(source, Compare(ledger), ledger.Sequence, Rejection: null)
            : new LedgerObservation(source, LedgerOutcome.Invalid, Sequence: null, read.Rejection);
        if (observation.Outcome is LedgerOutcome.Accepted or LedgerOutcome.Unchanged)
        {
            Effective = read.Value;
            _confirmedDigest = read.Value!.Digest;
        }
        else
        {
            _rejected = true;
        }

        _observations.Add(observation);
        return observation;
    }

    private LedgerOutcome Compare(RevocationLedger ledger)
    {
        RevocationLedger? effective = Effective;
        return effective switch
        {
            null => LedgerOutcome.Accepted,
            _ when ledger.Sequence > effective.Sequence => LedgerOutcome.Accepted,
            _ when ledger.Sequence < effective.Sequence => LedgerOutcome.Replayed,
            _ when string.Equals(ledger.Digest, effective.Digest, StringComparison.Ordinal) => LedgerOutcome.Unchanged,
            _ => LedgerOutcome.Conflicting,
        };
    }
}
