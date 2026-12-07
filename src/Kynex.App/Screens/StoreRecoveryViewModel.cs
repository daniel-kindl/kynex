using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>
/// The recovery view (AC-050, UPD-001 step 8): it tells why the store does not open, offers to save the recovery copy
/// from before the update to a file that the user picks, and lets the user try again. It never changes or deletes the
/// store or the recovery copy.
/// </summary>
internal sealed class StoreRecoveryViewModel : ObservableObject
{
    private const string COPY_NAME = "kynex-recovery-copy.db";

    private readonly StoreRecovery _recovery;
    private readonly IBackupFiles _files;
    private bool? _saved;

    /// <summary>Initializes a new instance of the <see cref="StoreRecoveryViewModel"/> class.</summary>
    /// <param name="recovery">What to show and offer.</param>
    /// <param name="files">The file picker.</param>
    public StoreRecoveryViewModel(StoreRecovery recovery, IBackupFiles files)
    {
        _recovery = recovery ?? throw new ArgumentNullException(nameof(recovery));
        _files = files ?? throw new ArgumentNullException(nameof(files));
        SaveCopyCommand = new AsyncCommand(SaveCopyAsync, () => CanSaveCopy);
        RetryCommand = new AsyncCommand(RetryAsync, () => CanRetry);
    }

    /// <summary>Gets the command that saves the recovery copy to a file that the user picks.</summary>
    public AsyncCommand SaveCopyCommand { get; }

    /// <summary>Gets the command that opens the store again.</summary>
    public AsyncCommand RetryCommand { get; }

    /// <summary>Gets a value indicating whether the store does not open for another reason.</summary>
    public bool IsUnknown => _recovery.Problem == StoreProblem.Unknown;

    /// <summary>Gets a value indicating whether a schema step of an update failed.</summary>
    public bool IsUpdateFailed => _recovery.Problem == StoreProblem.UpdateFailed;

    /// <summary>Gets a value indicating whether the free space is too small for the update.</summary>
    public bool IsLowStorage => _recovery.Problem == StoreProblem.LowStorage;

    /// <summary>Gets a value indicating whether the data comes from a newer version.</summary>
    public bool IsNewerData => _recovery.Problem == StoreProblem.NewerData;

    /// <summary>Gets a value indicating whether a recovery copy exists that the user can save.</summary>
    public bool CanSaveCopy => _recovery.RecoveryCopyPath is not null;

    /// <summary>
    /// Gets a value indicating whether the host can open the store again. Data from a newer version needs the newer
    /// version, so a new try cannot help.
    /// </summary>
    public bool CanRetry => _recovery.Retry is not null && _recovery.Problem != StoreProblem.NewerData;

    /// <summary>Gets a value indicating whether the last save completed.</summary>
    public bool IsCopySaved => _saved == true;

    /// <summary>Gets a value indicating whether the last save failed.</summary>
    public bool IsCopyNotSaved => _saved == false;

    private async Task SaveCopyAsync()
    {
        if (_recovery.RecoveryCopyPath is not { } path)
        {
            return;
        }

        bool? saved;
        try
        {
            FileStream source = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using (source.ConfigureAwait(true))
            {
                Stream? target = await _files.CreateAsync(COPY_NAME, CancellationToken.None).ConfigureAwait(true);
                if (target is null)
                {
                    saved = null;
                }
                else
                {
                    await using (target.ConfigureAwait(true))
                    {
                        await source.CopyToAsync(target).ConfigureAwait(true);
                    }

                    saved = true;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            saved = false;
        }

        _saved = saved;
        OnPropertyChanged(nameof(IsCopySaved));
        OnPropertyChanged(nameof(IsCopyNotSaved));
    }

    private Task RetryAsync()
    {
        _recovery.Retry?.Invoke();
        return Task.CompletedTask;
    }
}
