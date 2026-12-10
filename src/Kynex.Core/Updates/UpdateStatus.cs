using System;

namespace Kynex.Core.Updates;

/// <summary>The result of an update check, for the app to show (R-044, R-053).</summary>
public sealed record UpdateStatus
{
    /// <summary>Gets the outcome of the check.</summary>
    public UpdateCheckOutcome Outcome { get; init; }

    /// <summary>Gets why the last request failed, or <see cref="RetryCategory.None"/>.</summary>
    public RetryCategory Failure { get; init; }

    /// <summary>Gets the release that Kynex can offer, or null.</summary>
    public UpdateCandidate? Candidate { get; init; }

    /// <summary>Gets the state of the revocation ledger.</summary>
    public RevocationState Revocation { get; init; }

    /// <summary>
    /// Gets the effective revocation ledger in any revocation state, or null when Kynex has no authentic ledger. Kynex
    /// uses it to remove a revoked pending APK. Only the state <see cref="RevocationState.Fresh"/> can authorize a new
    /// download or installation.
    /// </summary>
    public RevocationLedger? Ledger { get; init; }

    /// <summary>Gets the sequence of the effective revocation ledger, or null.</summary>
    public long? LedgerSequence { get; init; }

    /// <summary>
    /// Gets a value indicating whether the ledger revokes the installed release. Kynex then shows a warning. It never
    /// removes the installed app (R-053).
    /// </summary>
    public bool InstalledRevoked { get; init; }

    /// <summary>Gets a value indicating whether the status comes from the cache and not from this check.</summary>
    public bool IsCached { get; init; }

    /// <summary>
    /// Gets a value indicating whether this check failed, or a request failed after the last completed check and a
    /// retry waits. A cached status that is not due can then still tell the user that Kynex could not check.
    /// </summary>
    public bool LastCheckFailed { get; init; }

    /// <summary>Gets the earliest instant of the next scheduled check, or null when it is due.</summary>
    public DateTimeOffset? NextScheduledCheck { get; init; }
}
