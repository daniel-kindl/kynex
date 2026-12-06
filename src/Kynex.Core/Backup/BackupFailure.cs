namespace Kynex.Core.Backup;

/// <summary>Why a backup or a restore did not complete. No failure changes the local data.</summary>
public enum BackupFailure
{
    /// <summary>No failure.</summary>
    None = 0,

    /// <summary>The file is not a Kynex backup file.</summary>
    NotABackup = 1,

    /// <summary>The password is wrong, or the encrypted file is damaged at its start.</summary>
    WrongPassword = 2,

    /// <summary>The file is damaged: a checksum, a size or the authentication of a part does not match.</summary>
    Damaged = 3,

    /// <summary>The file passes a limit of size, count or compression.</summary>
    TooLarge = 4,

    /// <summary>A newer version of Kynex made the file.</summary>
    NewerVersion = 5,

    /// <summary>The file has a record that is not valid, a duplicate identifier or a broken reference.</summary>
    InvalidContent = 6,

    /// <summary>A workout is active or paused, so the restore cannot start.</summary>
    WorkoutOpen = 7,

    /// <summary>The local data changed after the preview, so the choices may not apply.</summary>
    Changed = 8,

    /// <summary>The phone has not enough free storage.</summary>
    StorageFull = 9,

    /// <summary>The local store or the file could not complete the operation.</summary>
    StoreFailed = 10,
}
