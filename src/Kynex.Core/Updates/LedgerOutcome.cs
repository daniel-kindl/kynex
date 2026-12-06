namespace Kynex.Core.Updates;

/// <summary>What Kynex did with a revocation ledger that it read online.</summary>
public enum LedgerOutcome
{
    /// <summary>The ledger is authentic and has a higher sequence. It is now the effective ledger.</summary>
    Accepted = 0,

    /// <summary>The ledger is the same as the effective ledger. It confirms the effective ledger online.</summary>
    Unchanged = 1,

    /// <summary>The ledger has a lower sequence than the effective ledger (UPD-F05).</summary>
    Replayed = 2,

    /// <summary>The ledger has the sequence of the effective ledger, but other bytes.</summary>
    Conflicting = 3,

    /// <summary>The ledger is not authentic or not well formed.</summary>
    Invalid = 4,
}
