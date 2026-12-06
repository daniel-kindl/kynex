namespace Kynex.Core.Backup;

/// <summary>
/// Gets the outcomes of the backup commands. An outcome holds only categories and counts: never a file name, a password,
/// an identifier or the content of a record.
/// </summary>
public interface IBackupListener
{
    /// <summary>Called after an export wrote a complete file.</summary>
    /// <param name="summary">The summary of the file.</param>
    void OnExported(BackupSummary summary);

    /// <summary>Called when an export failed. The output can hold a part of a file.</summary>
    /// <param name="failure">The category of the failure.</param>
    void OnExportFailed(BackupFailure failure);

    /// <summary>Called when a picked file could not be copied, decrypted or validated, or the preview could not be made.</summary>
    /// <param name="failure">The category of the failure.</param>
    void OnCheckFailed(BackupFailure failure);

    /// <summary>Called after a restore put the restored data in place.</summary>
    /// <param name="mode">The restore mode.</param>
    /// <param name="written">The records that the restore added or replaced.</param>
    /// <param name="deleted">The records that the restore deleted or moved.</param>
    void OnRestored(RestoreMode mode, int written, int deleted);

    /// <summary>Called when a restore failed. The local data is the data from before the restore.</summary>
    /// <param name="failure">The category of the failure.</param>
    void OnRestoreFailed(BackupFailure failure);

    /// <summary>Called when the check at the launch found a restore that an earlier process did not end.</summary>
    /// <param name="recovery">What the check found and did.</param>
    void OnRecovered(RestoreRecovery recovery);
}
