namespace Kynex.Core.Updates;

/// <summary>
/// How much Kynex can rely on its revocation ledger (UPD-001 step 4). Only <see cref="Fresh"/> can authorize a new
/// installation. Kynex applies the revocations of its ledger in each state.
/// </summary>
public enum RevocationState
{
    /// <summary>Kynex has no authentic ledger.</summary>
    Missing = 0,

    /// <summary>Kynex has only the stored ledger and did not confirm it online in this check.</summary>
    CachedOnly = 1,

    /// <summary>Kynex confirmed the ledger online, but its issue time is outside the freshness window.</summary>
    Stale = 2,

    /// <summary>Kynex confirmed the ledger online in this check, and its issue time is inside the freshness window.</summary>
    Fresh = 3,

    /// <summary>An online ledger was not valid, was a replay or conflicted with the trusted ledger. Kynex fails closed.</summary>
    Rejected = 4,
}
