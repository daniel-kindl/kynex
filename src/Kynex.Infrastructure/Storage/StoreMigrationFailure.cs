namespace Kynex.Infrastructure.Storage;

/// <summary>Why the workout store could not move its schema to the current version.</summary>
public enum StoreMigrationFailure
{
    /// <summary>A schema step failed. The steps before it stay, and the recovery snapshot keeps the state from before the update.</summary>
    StepFailed = 0,

    /// <summary>SQLite could not open the file or read its schema version. The file did not change.</summary>
    OpenFailed = 1,

    /// <summary>The file has a newer schema version than this build knows. The file did not change.</summary>
    NewerSchema = 2,

    /// <summary>The free space is too small for the recovery snapshot. No schema step ran (UPD-F08).</summary>
    LowStorage = 3,

    /// <summary>Kynex could not make or verify the recovery snapshot. No schema step ran.</summary>
    SnapshotFailed = 4,
}
