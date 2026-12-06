namespace Kynex.Core.Updates;

/// <summary>Where a revocation ledger came from.</summary>
public enum LedgerSource
{
    /// <summary>The live ledger file on the default branch of the canonical repository.</summary>
    Live = 0,

    /// <summary>The ledger asset of the newest stable release.</summary>
    Release = 1,
}
