using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.Backup;

/// <summary>A restore with each conflict resolved: the writes that the store makes in one transaction.</summary>
/// <param name="Mode">The restore mode.</param>
/// <param name="Steps">The writes, one for each record that changes.</param>
/// <param name="Local">The digest of the phone at the time of the preview. The store refuses the plan when the phone changed.</param>
public sealed record RestorePlan(RestoreMode Mode, IReadOnlyList<RestoreStep> Steps, HistoryDigest Local)
{
    /// <summary>Gives the writes of a record kind.</summary>
    /// <param name="kind">The record kind.</param>
    /// <returns>The writes.</returns>
    public IReadOnlyList<RestoreStep> Of(RestoreKind kind)
    {
        return [.. Steps.Where(step => step.Key.Kind == kind)];
    }
}
