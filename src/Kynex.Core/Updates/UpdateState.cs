using System;

namespace Kynex.Core.Updates;

/// <summary>
/// The stored state of the updater (R-054). It holds only public release metadata, the trusted sequences, cache entity
/// tags and the check schedule, never health data. It is kept apart from the workout store, so that a restore of an old
/// backup cannot roll back the trusted sequences.
/// </summary>
public sealed record UpdateState
{
    /// <summary>Gets an empty state, before the first check.</summary>
    public static UpdateState Empty { get; } = new();

    /// <summary>Gets the manifest with the highest sequence that Kynex verified, or null.</summary>
    public TrustedManifest? TrustedManifest { get; init; }

    /// <summary>Gets the envelope of the trusted revocation ledger, or empty.</summary>
    public ReadOnlyMemory<byte> TrustedLedger { get; init; }

    /// <summary>Gets the sequence of the trusted revocation ledger, or null.</summary>
    public long? TrustedLedgerSequence { get; init; }

    /// <summary>Gets the envelope of the live ledger file from the last read, or empty.</summary>
    public ReadOnlyMemory<byte> LiveLedger { get; init; }

    /// <summary>Gets the entity tag of the live ledger file, or null.</summary>
    public string? LiveLedgerEntityTag { get; init; }

    /// <summary>Gets the cached release list, or null.</summary>
    public ReleaseListCache? ReleaseList { get; init; }

    /// <summary>Gets the signed manifest of the selected release, for the offline status, or null.</summary>
    public CachedCandidate? Candidate { get; init; }

    /// <summary>Gets the instant of the last completed check, or null.</summary>
    public DateTimeOffset? LastCompletedCheck { get; init; }

    /// <summary>Gets the instant before which a scheduled check waits after a failure, or null.</summary>
    public DateTimeOffset? NextAttemptAt { get; init; }

    /// <summary>Gets the instant before which no check sends a request, after a rate limit, or null.</summary>
    public DateTimeOffset? RateLimitedUntil { get; init; }

    /// <summary>Gets the number of failed checks since the last completed check.</summary>
    public int FailureCount { get; init; }
}
