using System;

namespace Kynex.Core.HealthSync;

/// <summary>The status of the Health Connect sync after its last run. It holds no record ID and no health data.</summary>
/// <param name="Export">The state of the export.</param>
/// <param name="Granted">The granted permissions.</param>
/// <param name="Pending">The changes in the queue that the sync still tries.</param>
/// <param name="Failed">The changes in the queue that Health Connect refused.</param>
/// <param name="NextAttemptAt">The earliest time of the next attempt after a failure, or null.</param>
/// <param name="LastFailure">The category of the last failed attempt, or none.</param>
/// <param name="IsRunning">True while a sync runs.</param>
public sealed record HealthSyncStatus(
    HealthExportState Export,
    HealthPermissions Granted,
    int Pending,
    int Failed,
    DateTimeOffset? NextAttemptAt,
    HealthFailure LastFailure,
    bool IsRunning)
{
    /// <summary>Gets the state of the import of the sessions of other apps.</summary>
    public HealthImportState Import { get; init; }

    /// <summary>Gets a value indicating whether the imported history can miss older changes, after an expired token.</summary>
    public bool HistoryLimited { get; init; }

    /// <summary>Gets the status before the first run.</summary>
    public static HealthSyncStatus Checking { get; } = new(
        HealthExportState.Checking,
        HealthPermissions.None,
        Pending: 0,
        Failed: 0,
        NextAttemptAt: null,
        HealthFailure.None,
        IsRunning: false);
}
