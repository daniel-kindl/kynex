using System;

namespace Kynex.App;

/// <summary>What the recovery view shows and offers when the workout store does not open (UPD-001 step 8).</summary>
/// <param name="Problem">Why the store does not open.</param>
public sealed record StoreRecovery(StoreProblem Problem)
{
    /// <summary>Gets the path of the recovery copy from before the update, or null when there is none.</summary>
    public string? RecoveryCopyPath { get; init; }

    /// <summary>Gets the action that opens the store again, or null when the host cannot try again.</summary>
    public Action? Retry { get; init; }
}
