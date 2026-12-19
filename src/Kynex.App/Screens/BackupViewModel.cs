using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Backup;

namespace Kynex.App.Screens;

/// <summary>
/// The backup screen: save a backup file with a password or, after an explicit choice, without one (R17), restore a
/// backup file (R17), and the limits of the Android backup.
/// </summary>
internal sealed class BackupViewModel : Screen
{
    private readonly BackupServices _backup;

    /// <summary>Initializes a new instance of the <see cref="BackupViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public BackupViewModel(ScreenContext context)
        : base(context)
    {
        _backup = context.Services.Backup ?? throw new InvalidOperationException("The host has no backup.");
        Restore = new RestorePanel(context, _backup, AskReplaceAsync);
        ExportCommand = new AsyncCommand(ExportAsync);
        BackCommand = CreateBackCommand();
    }

    /// <summary>Gets or sets the typed password of a new backup file.</summary>
    public string Password
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets the second entry of the password.</summary>
    public string PasswordRepeat
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the user chose to save a file without a password.</summary>
    public bool WithoutPassword
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && value)
            {
                Password = string.Empty;
                PasswordRepeat = string.Empty;
            }

            OnPropertyChanged(nameof(UsesPassword));
        }
    }

    /// <summary>Gets a value indicating whether the password fields show.</summary>
    public bool UsesPassword => !WithoutPassword;

    /// <summary>Gets the restore part of the screen.</summary>
    public RestorePanel Restore { get; }

    /// <summary>Gets the question that waits for an answer, or null.</summary>
    public Confirmation? Confirmation
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasConfirmation));
                OnPropertyChanged(nameof(HasOverlay));
                OnPropertyChanged(nameof(ShowsScreen));
            }
        }
    }

    /// <summary>Gets a value indicating whether a question shows.</summary>
    public bool HasConfirmation => Confirmation is not null;

    /// <summary>Gets a value indicating whether the screen shows: no question covers it.</summary>
    public bool ShowsScreen => !HasOverlay;

    /// <inheritdoc/>
    public override bool HasOverlay => Confirmation is not null;

    /// <summary>Gets the command that saves a backup file.</summary>
    public AsyncCommand ExportCommand { get; }

    /// <summary>Gets the command that goes back.</summary>
    public AsyncCommand BackCommand { get; }

    /// <inheritdoc/>
    public override Task ActivateAsync()
    {
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override bool TryCloseOverlay()
    {
        if (Confirmation is null)
        {
            return false;
        }

        Confirmation = null;
        return true;
    }

    /// <summary>Checks the password, asks where to save the file, and saves it.</summary>
    /// <returns>A task that completes when the screen shows the outcome.</returns>
    public async Task ExportAsync()
    {
        string? password = CheckPassword();
        if (password is null && !WithoutPassword)
        {
            return;
        }

        string name = Context.Formatter.Format(TextKey.BACKUP_FILE_NAME, Context.Services.Clock.GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Stream? output = await _backup.Files.CreateAsync(name, ScreenContext.NoCancel).ConfigureAwait(true);
        if (output is null)
        {
            return;
        }

        BackupResult<BackupSummary> result;
        await using (output.ConfigureAwait(true))
        {
            result = await _backup.Commands.ExportAsync(output, password, ScreenContext.NoCancel).ConfigureAwait(true);
        }

        // A result equal to the last one must still change, so the view brings it into view again.
        Status = null;
        Status = (result.Failure, password is null) switch
        {
            (BackupFailure.None, true) => Context.Formatter.Format(TextKey.BACKUP_SAVED_PLAIN, Context.Formatter.Count(result.Value!.Counts.Workouts)),
            (BackupFailure.None, false) => Context.Formatter.Format(TextKey.BACKUP_SAVED, Context.Formatter.Count(result.Value!.Counts.Workouts)),
            (BackupFailure.StorageFull, _) => BackupText.Failure(Context.Formatter, result.Failure),
            _ => Context.Formatter.Format(TextKey.BACKUP_EXPORT_FAILED),
        };
        Password = string.Empty;
        PasswordRepeat = string.Empty;
    }

    private string? CheckPassword()
    {
        if (WithoutPassword)
        {
            return null;
        }

        if (Password.Length == 0 && PasswordRepeat.Length == 0)
        {
            RejectInput(Context.Formatter.Format(TextKey.BACKUP_PASSWORD_NEEDED));
            return null;
        }

        switch (BackupPassword.Check(Password, PasswordRepeat))
        {
            case PasswordCheck.TooShort:
                RejectInput(Context.Formatter.Format(TextKey.BACKUP_PASSWORD_SHORT, Context.Formatter.Count(BackupPassword.MinimumLength)));
                return null;
            case PasswordCheck.Different:
                RejectInput(Context.Formatter.Format(TextKey.BACKUP_PASSWORD_DIFFERENT));
                return null;
            case PasswordCheck.Valid:
                ClearInputStatus();
                return Password;
            default:
                throw new InvalidOperationException("The password check is not defined.");
        }
    }

    private Task AskReplaceAsync(Func<Task> restore)
    {
        Confirmation = Confirmation.Destructive(
            Context.Formatter.Format(TextKey.RESTORE_REPLACE_TITLE),
            Context.Formatter.Format(TextKey.RESTORE_REPLACE_MESSAGE),
            Context.Formatter.Format(TextKey.RESTORE_CONFIRM_REPLACE),
            Context.Formatter.Format(TextKey.CANCEL),
            () => Confirmation = null,
            restore);
        return Task.CompletedTask;
    }
}
