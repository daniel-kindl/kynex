namespace Kynex.Core.Backup;

/// <summary>One write of a resolved restore.</summary>
/// <param name="Key">The record.</param>
/// <param name="Kind">What the restore writes.</param>
/// <param name="Revision">The revision of the written workout or tombstone. Zero for another record.</param>
public sealed record RestoreStep(RecordKey Key, RestoreStepKind Kind, long Revision);
