namespace Kynex.Infrastructure.Backup;

/// <summary>A point in a restore where a test can stop the process or make the restore fail.</summary>
internal enum RestoreStage
{
    /// <summary>The snapshot of the live file exists.</summary>
    Snapshot = 0,

    /// <summary>The staging copy has the restore and passed its check.</summary>
    Staging = 1,

    /// <summary>The pending marker exists.</summary>
    Pending = 2,

    /// <summary>The copy into the live file completed. The check of the live file did not run yet.</summary>
    Copy = 3,

    /// <summary>The live file passed its check. The work files still exist.</summary>
    Live = 4,
}
