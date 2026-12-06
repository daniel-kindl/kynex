namespace Kynex.Core.Backup;

/// <summary>What the check at the launch found about the last restore.</summary>
public enum RestoreRecovery
{
    /// <summary>No restore was in progress.</summary>
    None = 0,

    /// <summary>A restore stopped before its copy completed. The local data is the data from before the restore.</summary>
    NotApplied = 1,

    /// <summary>A restore stopped after its copy completed. The restored data is in place.</summary>
    Completed = 2,

    /// <summary>The copy of a restore completed, but the check failed. Kynex put back the data from before the restore.</summary>
    RolledBack = 3,

    /// <summary>The check could not complete. The work files stay, and the next launch checks again.</summary>
    Failed = 4,
}
