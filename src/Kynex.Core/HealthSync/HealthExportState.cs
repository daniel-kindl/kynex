namespace Kynex.Core.HealthSync;

/// <summary>The state of the export of Kynex workouts to Health Connect, for the status in the UI.</summary>
public enum HealthExportState
{
    /// <summary>The sync did not finish its first check yet.</summary>
    Checking = 0,

    /// <summary>Health Connect is not available on this device.</summary>
    Unavailable = 1,

    /// <summary>The user never granted a Health Connect permission. Workouts stay only on this phone.</summary>
    Off = 2,

    /// <summary>A permission that the export needs is missing. Changes wait in the queue.</summary>
    PermissionNeeded = 3,

    /// <summary>Changes wait in the queue. No attempt failed.</summary>
    Waiting = 4,

    /// <summary>An attempt failed. The sync tries again at the next attempt time.</summary>
    Retrying = 5,

    /// <summary>Health Connect refused a change. Only a correction or a manual retry tries it again.</summary>
    Failed = 6,

    /// <summary>Health Connect has each Kynex change.</summary>
    UpToDate = 7,
}
