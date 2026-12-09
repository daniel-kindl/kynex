namespace Kynex.ReleaseTool;

/// <summary>The canonical bytes of a new revocation ledger, or why the tool did not write them.</summary>
/// <param name="Bytes">The ledger bytes to sign, or null when there is a problem.</param>
/// <param name="Sequence">The sequence of the new ledger, or 0 when there is a problem.</param>
/// <param name="Problem">The problem, or None.</param>
internal sealed record LedgerPlan(byte[]? Bytes, long Sequence, ReleaseProblem Problem);
