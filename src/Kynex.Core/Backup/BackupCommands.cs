using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Backup;

/// <summary>
/// The backup and restore commands of the app. Each command gives the category of a failure in place of an exception,
/// and sends each outcome to the listener. No failure changes the local data.
/// </summary>
/// <param name="store">The backup store.</param>
/// <param name="listener">The listener for the outcomes.</param>
/// <param name="clock">The clock.</param>
public sealed class BackupCommands(IBackupStore store, IBackupListener listener, TimeProvider clock)
{
    private readonly IBackupStore _store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly IBackupListener _listener = listener ?? throw new ArgumentNullException(nameof(listener));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    /// <summary>Writes the complete local history to a backup file.</summary>
    /// <param name="output">The output.</param>
    /// <param name="password">The password that encrypts the file, or null for a file that is not encrypted.</param>
    /// <param name="cancellationToken">Cancels the start of the export.</param>
    /// <returns>The summary of the file, or the category of the failure.</returns>
    /// <exception cref="ArgumentException">The password is shorter than <see cref="BackupPassword.MinimumLength"/>.</exception>
    public async Task<BackupResult<BackupSummary>> ExportAsync(Stream output, string? password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (password is not null && BackupPassword.Check(password, password) != PasswordCheck.Valid)
        {
            throw new ArgumentException("The password is too short.", nameof(password));
        }

        try
        {
            BackupSummary summary = await _store.ExportAsync(output, _clock.GetUtcNow(), password, cancellationToken).ConfigureAwait(false);
            _listener.OnExported(summary);
            return new BackupResult<BackupSummary>(summary, BackupFailure.None);
        }
        catch (BackupException exception)
        {
            _listener.OnExportFailed(exception.Failure);
            return new BackupResult<BackupSummary>(Value: null, exception.Failure);
        }
    }

    /// <summary>Writes a plain, not encrypted SQLite copy of the whole database, with the heart rate, to an output.</summary>
    /// <param name="output">The output.</param>
    /// <param name="cancellationToken">Cancels the start of the export.</param>
    /// <returns><see cref="BackupFailure.None"/>, or the category of the failure.</returns>
    public async Task<BackupFailure> ExportDatabaseAsync(Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        try
        {
            await _store.ExportDatabaseAsync(output, cancellationToken).ConfigureAwait(false);
            return BackupFailure.None;
        }
        catch (BackupException exception)
        {
            _listener.OnExportFailed(exception.Failure);
            return exception.Failure;
        }
    }

    /// <summary>Copies a picked file into the work folder.</summary>
    /// <param name="file">The picked file.</param>
    /// <param name="cancellationToken">Cancels the copy.</param>
    /// <returns>The staged file, or the category of the failure.</returns>
    public async Task<BackupResult<StagedBackup>> StageAsync(Stream file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        try
        {
            StagedBackup staged = await _store.StageAsync(file, cancellationToken).ConfigureAwait(false);
            return new BackupResult<StagedBackup>(staged, BackupFailure.None);
        }
        catch (BackupException exception)
        {
            _listener.OnCheckFailed(exception.Failure);
            return new BackupResult<StagedBackup>(Value: null, exception.Failure);
        }
    }

    /// <summary>
    /// Decrypts and validates a staged file. A wrong password keeps the staged file, so the user can try again. Each other
    /// failure deletes it.
    /// </summary>
    /// <param name="staged">The staged file.</param>
    /// <param name="password">The password of an encrypted file, or null.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>The contents of the file, or the category of the failure.</returns>
    public async Task<BackupResult<BackupContents>> OpenAsync(StagedBackup staged, string? password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(staged);
        try
        {
            BackupContents contents = await _store.OpenAsync(staged, password, cancellationToken).ConfigureAwait(false);
            return new BackupResult<BackupContents>(contents, BackupFailure.None);
        }
        catch (BackupException exception)
        {
            _listener.OnCheckFailed(exception.Failure);
            if (exception.Failure != BackupFailure.WrongPassword)
            {
                _store.Discard(staged);
            }

            return new BackupResult<BackupContents>(Value: null, exception.Failure);
        }
    }

    /// <summary>Compares a validated file with the local history.</summary>
    /// <param name="contents">The contents of the file.</param>
    /// <param name="mode">The restore mode.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The preview, or the category of the failure.</returns>
    public async Task<BackupResult<RestorePreview>> PreviewAsync(BackupContents contents, RestoreMode mode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contents);
        try
        {
            HistoryDigest local = await _store.ReadLocalAsync(cancellationToken).ConfigureAwait(false);
            return new BackupResult<RestorePreview>(RestorePlanner.Preview(contents.Digest, local, mode), BackupFailure.None);
        }
        catch (BackupException exception)
        {
            _listener.OnCheckFailed(exception.Failure);
            return new BackupResult<RestorePreview>(Value: null, exception.Failure);
        }
    }

    /// <summary>
    /// Restores a staged file with a resolved plan. A success deletes the staged file. A failure keeps it, so the user can
    /// make a new preview and try again.
    /// </summary>
    /// <param name="staged">The staged file.</param>
    /// <param name="plan">The resolved plan.</param>
    /// <param name="cancellationToken">Cancels the start of the restore.</param>
    /// <returns><see cref="BackupFailure.None"/>, or the category of the failure.</returns>
    public async Task<BackupFailure> RestoreAsync(StagedBackup staged, RestorePlan plan, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(staged);
        ArgumentNullException.ThrowIfNull(plan);
        try
        {
            await _store.RestoreAsync(staged, plan, _clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        }
        catch (BackupException exception)
        {
            _listener.OnRestoreFailed(exception.Failure);
            return exception.Failure;
        }

        _store.Discard(staged);
        int deleted = plan.Steps.Count(static step => step.Kind is RestoreStepKind.Delete or RestoreStepKind.MoveThenDelete or RestoreStepKind.InsertTombstone);
        _listener.OnRestored(plan.Mode, plan.Steps.Count - deleted, deleted);
        return BackupFailure.None;
    }

    /// <summary>Deletes a staged file after a cancel.</summary>
    /// <param name="staged">The staged file.</param>
    public void Discard(StagedBackup staged)
    {
        _store.Discard(staged);
    }

    /// <summary>Finishes or rolls back a restore that an earlier process did not end. The app calls it at each launch.</summary>
    /// <param name="cancellationToken">Cancels the start of the check.</param>
    /// <returns>What the check found.</returns>
    public async Task<RestoreRecovery> RecoverAsync(CancellationToken cancellationToken)
    {
        RestoreRecovery recovery;
        try
        {
            recovery = await _store.RecoverAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (BackupException)
        {
            recovery = RestoreRecovery.Failed;
        }

        if (recovery != RestoreRecovery.None)
        {
            _listener.OnRecovered(recovery);
        }

        return recovery;
    }
}
