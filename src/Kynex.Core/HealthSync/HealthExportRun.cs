using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.HealthSync;

/// <summary>The export state of one sync run in memory: the queue and the mappings as the run changes them.</summary>
internal sealed class HealthExportRun
{
    /// <summary>Gets a value indicating whether the run read the local state.</summary>
    public bool Started { get; private set; }

    /// <summary>Gets the queue as the run changes it.</summary>
    public List<HealthQueueEntry> Queue { get; private set; } = [];

    /// <summary>Gets the mappings as the run changes them.</summary>
    public Dictionary<Guid, HealthExportMapping> Mappings { get; private set; } = [];

    /// <summary>Gets or sets a value indicating whether a missing permission blocks the export.</summary>
    public bool Blocked { get; set; }

    /// <summary>Gets or sets the workouts whose records Health Connect confirmed in this run.</summary>
    public int Exported { get; set; }

    /// <summary>Gets or sets the deleted workouts whose records Health Connect removed in this run.</summary>
    public int Deleted { get; set; }

    /// <summary>Gets or sets the outcome of the import of this run, or null when the run did not import.</summary>
    public HealthImportOutcome? Import { get; set; }

    /// <summary>Gives the status of a queue.</summary>
    /// <param name="state">A state that the run set, or null to take the state from the queue.</param>
    /// <param name="granted">The granted permissions.</param>
    /// <param name="queue">The queue.</param>
    /// <returns>The status.</returns>
    public static HealthSyncStatus Status(HealthExportState? state, HealthPermissions granted, IReadOnlyList<HealthQueueEntry> queue)
    {
        HealthQueueEntry[] pending = [.. queue.Where(static entry => !entry.IsTerminal)];
        HealthQueueEntry[] failed = [.. queue.Where(static entry => entry.IsTerminal)];
        HealthQueueEntry? lastFailed = pending.FirstOrDefault(static entry => entry.LastFailure != HealthFailure.None) ?? failed.FirstOrDefault();
        return new HealthSyncStatus(
            state ?? StateOf(pending.Length, failed.Length, lastFailed is not null),
            granted,
            pending.Length,
            failed.Length,
            pending.Select(static entry => entry.NextAttemptAt).Where(static at => at is not null).Min(),
            lastFailed?.LastFailure ?? HealthFailure.None,
            IsRunning: false);
    }

    /// <summary>Reads the queue that the local state needs and the mappings.</summary>
    /// <param name="snapshot">The local state.</param>
    public void Start(HealthExportSnapshot snapshot)
    {
        Queue = HealthExportPlan.Queue(snapshot);
        Mappings = snapshot.Mappings.ToDictionary(static mapping => mapping.SessionId);
        Started = true;
    }

    /// <summary>
    /// Gives the status of the queue of this run. A blocked run has no next attempt time: only a change of the permission,
    /// the app coming to the front or a manual retry can unblock it, and each one starts a run.
    /// </summary>
    /// <param name="granted">The granted permissions.</param>
    /// <returns>The status.</returns>
    public HealthSyncStatus Status(HealthPermissions granted)
    {
        return Blocked
            ? Status(HealthExportState.PermissionNeeded, granted, Queue) with { NextAttemptAt = null }
            : Status(state: null, granted, Queue);
    }

    private static HealthExportState StateOf(int pending, int failed, bool anyFailure)
    {
        return (failed > 0, anyFailure, pending > 0) switch
        {
            (true, _, _) => HealthExportState.Failed,
            (false, true, _) => HealthExportState.Retrying,
            (false, false, true) => HealthExportState.Waiting,
            _ => HealthExportState.UpToDate,
        };
    }
}
