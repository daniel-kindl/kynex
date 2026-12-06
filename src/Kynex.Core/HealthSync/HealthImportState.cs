namespace Kynex.Core.HealthSync;

/// <summary>The state of the import of the sessions of other apps, for the status in the UI.</summary>
public enum HealthImportState
{
    /// <summary>The user did not grant the read permission, and Kynex has no imported session.</summary>
    Off = 0,

    /// <summary>The read permission is missing. The imported sessions stay, but they can be out of date.</summary>
    Stale = 1,

    /// <summary>The last read failed. The sync tries again at the next attempt time.</summary>
    Retrying = 2,

    /// <summary>The imported sessions have each change that Health Connect gave.</summary>
    UpToDate = 3,
}
