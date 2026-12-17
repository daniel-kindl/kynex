using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Backup;

/// <summary>Writes the local history of the workout store to a backup file, and restores a backup file into the store.</summary>
public sealed class SqliteBackupStore : IBackupStore
{
    private const string EXPORT = "export backup";
    private const string READ_LOCAL = "read local digest";
    private const int COPY_BUFFER = 81920;

    private readonly SqliteWorkoutStore _store;
    private readonly RestoreFiles _files;
    private readonly BackupLimits _limits;
    private readonly StagingRestore _restore;

    /// <summary>Initializes a new instance of the <see cref="SqliteBackupStore"/> class.</summary>
    /// <param name="store">The workout store.</param>
    /// <param name="workFolder">The work folder. It must be in the no-backup folder of the app.</param>
    public SqliteBackupStore(SqliteWorkoutStore store, string workFolder)
        : this(store, workFolder, BackupLimits.Default, static _ => RestoreFault.None)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SqliteBackupStore"/> class with test limits and a test fault.</summary>
    /// <param name="store">The workout store.</param>
    /// <param name="workFolder">The work folder.</param>
    /// <param name="limits">The limits of a file.</param>
    /// <param name="fault">What a test does at each stage of a restore.</param>
    internal SqliteBackupStore(SqliteWorkoutStore store, string workFolder, BackupLimits limits, Func<RestoreStage, RestoreFault> fault)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(workFolder);
        _store = store;
        _files = new RestoreFiles(workFolder);
        _limits = limits;
        _restore = new StagingRestore(store.DatabasePath, _files, fault);
    }

    /// <inheritdoc/>
    public async Task<BackupSummary> ExportAsync(Stream output, DateTimeOffset createdAt, string? password, CancellationToken cancellationToken)
    {
        try
        {
            return await _store.RunAsync(EXPORT, deferred: true, (connection, transaction) =>
            {
                HistoryExport export = new(connection, transaction);
                if (password is null)
                {
                    return BackupWriter.Write(output, export.ReadLibrary(), export.ReadWorkouts(), createdAt);
                }

                using EncryptingStream encrypting = BackupEncryption.Encrypt(output, password);
                BackupSummary summary = BackupWriter.Write(encrypting, export.ReadLibrary(), export.ReadWorkouts(), createdAt);
                encrypting.Complete();
                return summary with { IsEncrypted = true };
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is WorkoutStoreException or IOException or UnauthorizedAccessException)
        {
            throw new BackupException(BackupFailure.StoreFailed, "The backup file could not be written.", exception);
        }
    }

    /// <inheritdoc/>
    public Task ExportDatabaseAsync(Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        return Task.Run(() => Guard(() =>
        {
            _files.Prepare();
            string path = _files.Export(Guid.NewGuid());
            try
            {
                if (!_store.TrySnapshot(path))
                {
                    throw new BackupException(BackupFailure.StoreFailed, "The database could not be copied.");
                }

                using FileStream copy = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                copy.CopyTo(output, COPY_BUFFER);
                output.Flush();
                return true;
            }
            finally
            {
                File.Delete(path);
            }
        }), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<StagedBackup> StageAsync(Stream file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Task.Run(() => Guard(() =>
        {
            _files.Prepare();
            Guid id = Guid.NewGuid();
            string path = _files.Picked(id);
            try
            {
                using FileStream copy = new(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
                CopyWithLimit(file, copy, cancellationToken);
                copy.Position = 0;
                return new StagedBackup(id, EncryptionHeader.IsEncrypted(copy));
            }
            catch
            {
                _files.DeleteStaged(id);
                throw;
            }
        }), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<BackupContents> OpenAsync(StagedBackup staged, string? password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(staged);
        return Task.Run(() => Guard(() =>
        {
            if (staged.IsEncrypted)
            {
                Decrypt(staged, password);
            }

            using FileStream file = new(PlainPath(staged), FileMode.Open, FileAccess.Read, FileShare.Read);
            (BackupSummary summary, HistoryDigest digest) = Inspect(file, _limits);
            return new BackupContents(summary with { IsEncrypted = staged.IsEncrypted }, digest);
        }), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<HistoryDigest> ReadLocalAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _store.RunAsync(READ_LOCAL, deferred: true, LocalDigest.Read, cancellationToken).ConfigureAwait(false);
        }
        catch (WorkoutStoreException exception)
        {
            throw new BackupException(BackupFailure.StoreFailed, "The local data could not be read.", exception);
        }
    }

    /// <inheritdoc/>
    public Task RestoreAsync(StagedBackup staged, RestorePlan plan, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(staged);
        ArgumentNullException.ThrowIfNull(plan);
        return _store.RunExclusiveAsync(() => Guard(() =>
        {
            RequireSpace(PlainPath(staged));
            _restore.Run(PlainPath(staged), plan, now, _limits);
            return true;
        }), cancellationToken);
    }

    /// <inheritdoc/>
    public void Discard(StagedBackup staged)
    {
        ArgumentNullException.ThrowIfNull(staged);
        _files.DeleteStaged(staged.Id);
    }

    /// <inheritdoc/>
    public Task<RestoreRecovery> RecoverAsync(CancellationToken cancellationToken)
    {
        return _store.RunExclusiveAsync(() => Guard(_restore.Recover), cancellationToken);
    }

    /// <summary>Reads a backup file that is not encrypted, and checks all of it.</summary>
    /// <param name="file">The file. The stream must be able to seek.</param>
    /// <param name="limits">The limits.</param>
    /// <returns>The summary and the digest of the file.</returns>
    /// <exception cref="BackupException">The file is not a valid backup file.</exception>
    internal static (BackupSummary Summary, HistoryDigest Digest) Inspect(Stream file, BackupLimits limits)
    {
        using BackupReader reader = BackupReader.Open(file, limits);
        return (reader.Summary, reader.Validate());
    }

    private static T Guard<T>(Func<T> work)
    {
        try
        {
            return work();
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            throw new BackupException(BackupFailure.StoreFailed, "The backup store could not complete the operation.", exception);
        }
        catch (Exception exception) when (exception is InvalidDataException or FormatException or JsonException)
        {
            throw new BackupException(BackupFailure.InvalidContent, "A record cannot be read.", exception);
        }
    }

    private void CopyWithLimit(Stream source, Stream destination, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[COPY_BUFFER];
        long total = 0;
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            total += read;
            if (total > _limits.FileBytes)
            {
                throw new BackupException(BackupFailure.TooLarge, "The backup file is larger than the limit.");
            }

            destination.Write(buffer, 0, read);
        }
    }

    private void Decrypt(StagedBackup staged, string? password)
    {
        if (password is null)
        {
            throw new BackupException(BackupFailure.WrongPassword, "The backup file needs its password.");
        }

        string target = _files.Decrypted(staged.Id);
        try
        {
            using FileStream input = new(_files.Picked(staged.Id), FileMode.Open, FileAccess.Read, FileShare.Read);
            using FileStream output = new(target, FileMode.Create, FileAccess.Write, FileShare.None);
            BackupEncryption.Decrypt(input, output, password);
        }
        catch
        {
            File.Delete(target);
            throw;
        }
    }

    private string PlainPath(StagedBackup staged)
    {
        return staged.IsEncrypted ? _files.Decrypted(staged.Id) : _files.Picked(staged.Id);
    }

    /// <summary>
    /// Estimates the free storage that a restore needs: a snapshot and a staging copy of the store, the data of the file in
    /// the staging copy, and the same data again as the growth of the live store.
    /// </summary>
    /// <param name="storeBytes">The size of the store on the phone.</param>
    /// <param name="incomingBytes">The uncompressed size of the data in the file.</param>
    /// <returns>The bytes that the restore needs.</returns>
    internal static long SpaceNeeded(long storeBytes, long incomingBytes)
    {
        return (3 * storeBytes) + (2 * incomingBytes);
    }

    /// <summary>Gives the uncompressed size of the data in a backup file: the sum of its entries.</summary>
    /// <param name="archive">The path of the validated ZIP file.</param>
    /// <returns>The size in bytes.</returns>
    internal static long IncomingBytes(string archive)
    {
        using ZipArchive zip = ZipFile.OpenRead(archive);
        return zip.Entries.Sum(static entry => entry.Length);
    }

    private void RequireSpace(string archive)
    {
        long needed = SpaceNeeded(new FileInfo(_store.DatabasePath).Length, IncomingBytes(archive));
        long available;
        try
        {
            available = new DriveInfo(Path.GetDirectoryName(Path.GetFullPath(_store.DatabasePath))!).AvailableFreeSpace;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return;
        }

        if (available < needed)
        {
            throw new BackupException(BackupFailure.StorageFull, "The phone has not enough free storage for the restore.");
        }
    }
}
