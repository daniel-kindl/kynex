using System;

namespace Kynex.Core.HealthSync;

/// <summary>The outcome of one import, for the status and the run counts.</summary>
/// <param name="historyLimited">True when the stored history was already limited.</param>
internal sealed class HealthImportOutcome(bool historyLimited)
{
    /// <summary>Gets the state of the import.</summary>
    public HealthImportState State { get; private set; } = HealthImportState.Off;

    /// <summary>Gets or sets a value indicating whether the imported history can miss older changes.</summary>
    public bool HistoryLimited { get; set; } = historyLimited;

    /// <summary>Gets the time of the next read after a failed read, or null.</summary>
    public DateTimeOffset? NextAttemptAt { get; private set; }

    /// <summary>Gets or sets the projections that the import wrote or replaced.</summary>
    public int Imported { get; set; }

    /// <summary>Gets or sets the projections that the import removed.</summary>
    public int Removed { get; set; }

    /// <summary>Marks the import as blocked by a missing read permission.</summary>
    /// <param name="hasProjections">True when imported sessions stay from before.</param>
    /// <returns>This outcome.</returns>
    public HealthImportOutcome Blocked(bool hasProjections)
    {
        State = hasProjections ? HealthImportState.Stale : HealthImportState.Off;
        return this;
    }

    /// <summary>Marks the import as waiting for its next read after a failed read.</summary>
    /// <param name="nextAttemptAt">The time of the next read.</param>
    /// <returns>This outcome.</returns>
    public HealthImportOutcome Waiting(DateTimeOffset nextAttemptAt)
    {
        State = HealthImportState.Retrying;
        NextAttemptAt = nextAttemptAt;
        return this;
    }

    /// <summary>Marks the import as complete.</summary>
    /// <returns>This outcome.</returns>
    public HealthImportOutcome Done()
    {
        State = HealthImportState.UpToDate;
        return this;
    }

    /// <summary>Adds the import state to the status of the export.</summary>
    /// <param name="status">The status of the export.</param>
    /// <returns>The status of the sync.</returns>
    public HealthSyncStatus Apply(HealthSyncStatus status)
    {
        DateTimeOffset? next = (status.NextAttemptAt, NextAttemptAt) switch
        {
            ({ } export, { } import) => export < import ? export : import,
            (null, { } import) => import,
            _ => status.NextAttemptAt,
        };
        return status with { Import = State, HistoryLimited = HistoryLimited, NextAttemptAt = next };
    }
}
