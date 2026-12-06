using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.HealthSync;

/// <summary>
/// Compares the local state with the ownership mapping (invariant 9). A completed workout with a revision that Health
/// Connect does not have needs a write. A tombstone of a workout that Kynex tried to write needs a delete. Local commands
/// write nothing for the sync, so this comparison finds each change, also after a process kill.
/// </summary>
internal static class HealthExportPlan
{
    /// <summary>Gives the queue that the local state needs. An entry for the same change keeps its retry state.</summary>
    /// <param name="snapshot">The local state.</param>
    /// <returns>The entries, in the order of the workout identifiers.</returns>
    public static List<HealthQueueEntry> Queue(HealthExportSnapshot snapshot)
    {
        Dictionary<Guid, HealthExportMapping> mappings = snapshot.Mappings.ToDictionary(static mapping => mapping.SessionId);
        Dictionary<Guid, HealthQueueEntry> existing = snapshot.Queue.ToDictionary(static entry => entry.SessionId);
        List<HealthQueueEntry> queue = [];
        foreach (LocalRevision workout in snapshot.Workouts)
        {
            HealthExportMapping? mapping = mappings.GetValueOrDefault(workout.SessionId);
            if (mapping is null || mapping.ExportedRevision < workout.Revision)
            {
                queue.Add(Keep(existing, workout, HealthQueueOperation.Upsert));
            }
        }

        foreach (LocalRevision tombstone in snapshot.Tombstones)
        {
            if (mappings.GetValueOrDefault(tombstone.SessionId) is { Deleted: false })
            {
                queue.Add(Keep(existing, tombstone, HealthQueueOperation.Delete));
            }
        }

        queue.Sort(static (left, right) => left.SessionId.CompareTo(right.SessionId));
        return queue;
    }

    /// <summary>Tells if two queues have the same entries.</summary>
    /// <param name="left">One queue.</param>
    /// <param name="right">The other queue.</param>
    /// <returns>True when each entry of one is in the other.</returns>
    public static bool SameEntries(IReadOnlyCollection<HealthQueueEntry> left, IReadOnlyCollection<HealthQueueEntry> right)
    {
        return left.Count == right.Count && left.All(right.Contains);
    }

    private static HealthQueueEntry Keep(Dictionary<Guid, HealthQueueEntry> existing, LocalRevision change, HealthQueueOperation operation)
    {
        return existing.GetValueOrDefault(change.SessionId) is { } entry && entry.Operation == operation && entry.Revision == change.Revision
            ? entry
            : HealthQueueEntry.New(change.SessionId, operation, change.Revision);
    }
}
