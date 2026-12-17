using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Backup;

/// <summary>
/// The store side of a backup and a restore. Each failure is a <see cref="BackupException"/> with a category, and no
/// failure changes the local data.
/// </summary>
public interface IBackupStore
{
    /// <summary>Writes the complete local history to a backup file in one consistent state.</summary>
    /// <param name="output">The output.</param>
    /// <param name="createdAt">When the backup starts.</param>
    /// <param name="password">The password that encrypts the file, or null for a file that is not encrypted.</param>
    /// <param name="cancellationToken">Cancels the start of the export.</param>
    /// <returns>The summary of the file.</returns>
    Task<BackupSummary> ExportAsync(Stream output, DateTimeOffset createdAt, string? password, CancellationToken cancellationToken);

    /// <summary>
    /// Writes a plain copy of the whole SQLite database to the output: a verified snapshot, not encrypted, with the heart
    /// rate included. The copy goes through a temporary file in the work folder, which the store always deletes.
    /// </summary>
    /// <param name="output">The output.</param>
    /// <param name="cancellationToken">Cancels the start of the export.</param>
    /// <returns>A task that completes when the output has the whole copy.</returns>
    Task ExportDatabaseAsync(Stream output, CancellationToken cancellationToken);

    /// <summary>Copies a picked file into the work folder, so the restore does not depend on the picker after this step.</summary>
    /// <param name="file">The picked file.</param>
    /// <param name="cancellationToken">Cancels the copy.</param>
    /// <returns>The staged file.</returns>
    Task<StagedBackup> StageAsync(Stream file, CancellationToken cancellationToken);

    /// <summary>Decrypts a staged file when it is encrypted, and checks all of it.</summary>
    /// <param name="staged">The staged file.</param>
    /// <param name="password">The password of an encrypted file, or null.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>The summary and the digest of the file.</returns>
    Task<BackupContents> OpenAsync(StagedBackup staged, string? password, CancellationToken cancellationToken);

    /// <summary>Reads the digest of the local history.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The digest.</returns>
    Task<HistoryDigest> ReadLocalAsync(CancellationToken cancellationToken);

    /// <summary>Restores a staged file with a resolved plan, atomically.</summary>
    /// <param name="staged">The staged file. The store opened it before.</param>
    /// <param name="plan">The plan.</param>
    /// <param name="now">The time of the restore.</param>
    /// <param name="cancellationToken">Cancels the start of the restore.</param>
    /// <returns>A task that completes when the restored data is in place.</returns>
    Task RestoreAsync(StagedBackup staged, RestorePlan plan, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Deletes the work files of a staged file.</summary>
    /// <param name="staged">The staged file.</param>
    void Discard(StagedBackup staged);

    /// <summary>Finishes or rolls back a restore that an earlier process did not end, and deletes the work files.</summary>
    /// <param name="cancellationToken">Cancels the start of the check.</param>
    /// <returns>What the check found.</returns>
    Task<RestoreRecovery> RecoverAsync(CancellationToken cancellationToken);
}
