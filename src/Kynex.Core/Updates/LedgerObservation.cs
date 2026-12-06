namespace Kynex.Core.Updates;

/// <summary>The result of one ledger that Kynex read online.</summary>
/// <param name="Source">Where the ledger came from.</param>
/// <param name="Outcome">What Kynex did with it.</param>
/// <param name="Sequence">The ledger sequence, or null when the ledger was not authentic.</param>
/// <param name="Rejection">The reason when the ledger was not authentic or not well formed, else null.</param>
public sealed record LedgerObservation(LedgerSource Source, LedgerOutcome Outcome, long? Sequence, ReleaseRejection? Rejection);
