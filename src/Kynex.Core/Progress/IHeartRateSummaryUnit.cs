using System;

namespace Kynex.Core.Progress;

/// <summary>
/// Reads and saves the stored heart rate summary of a completed workout inside the transaction of a unit. The summary is
/// derived data: it counts only for the workout revision and the zone revision that it was made for.
/// </summary>
public interface IHeartRateSummaryUnit
{
    /// <summary>Finds the stored summary of a workout.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="sessionRevision">The revision of the workout now.</param>
    /// <param name="zoneRevision">The revision of the newest zone view of the workout now, or -1 when it has none.</param>
    /// <returns>The summary, or null when the store has none for these revisions.</returns>
    HeartRateSummary? FindHeartRateSummary(Guid sessionId, long sessionRevision, int zoneRevision);

    /// <summary>
    /// Saves the summary of a workout in place of the one before. The store keeps nothing when the workout no longer
    /// exists or has another revision.
    /// </summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="sessionRevision">The revision of the workout that the summary was made for.</param>
    /// <param name="zoneRevision">The revision of the zone view that the summary was made for, or -1 for none.</param>
    /// <param name="summary">The summary.</param>
    void SaveHeartRateSummary(Guid sessionId, long sessionRevision, int zoneRevision, HeartRateSummary summary);
}
