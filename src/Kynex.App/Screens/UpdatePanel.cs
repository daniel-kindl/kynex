using System;
using System.Globalization;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Updates;

namespace Kynex.App.Screens;

/// <summary>
/// The Updates group of Settings (R20 to R22): Check for updates, Update to X.Y.Z, the download progress with Cancel,
/// and one status line. It reads the status of the updater after each command and once a second.
/// </summary>
internal sealed class UpdatePanel : ObservableObject
{
    private readonly ScreenContext _context;
    private readonly Updater _updater;
    private UpdateStatus _shown = UpdateStatus.Initial;

    /// <summary>Initializes a new instance of the <see cref="UpdatePanel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="updater">The updater of the process.</param>
    public UpdatePanel(ScreenContext context, Updater updater)
    {
        _context = context;
        _updater = updater;
        CheckCommand = new AsyncCommand(CheckAsync, () => ShowsCheck);
        UpdateCommand = new AsyncCommand(UpdateAsync, () => ShowsUpdate);
        CancelCommand = new AsyncCommand(CancelAsync, () => ShowsProgress);
        Show(updater.Status);
    }

    /// <summary>Gets the command that checks for an update.</summary>
    public AsyncCommand CheckCommand { get; }

    /// <summary>Gets the command that downloads the offered release and hands it to the Android installer.</summary>
    public AsyncCommand UpdateCommand { get; }

    /// <summary>Gets the command that cancels the download.</summary>
    public AsyncCommand CancelCommand { get; }

    /// <summary>Gets a value indicating whether Check for updates shows: no release is offered and nothing runs.</summary>
    public bool ShowsCheck => _shown.Phase is UpdatePhase.Idle or UpdatePhase.UpToDate;

    /// <summary>Gets a value indicating whether a check runs.</summary>
    public bool IsChecking => _shown.Phase is UpdatePhase.Checking;

    /// <summary>Gets a value indicating whether Update to X.Y.Z shows.</summary>
    public bool ShowsUpdate => _shown.HasOffer;

    /// <summary>Gets the label of the update button, with the version.</summary>
    public string UpdateLabel => _shown.Offer is { } offer ? _context.Formatter.Format(TextKey.UPDATE_TO, offer.Version.ToString()) : string.Empty;

    /// <summary>Gets a value indicating whether the download progress and Cancel show.</summary>
    public bool ShowsProgress => _shown.Phase is UpdatePhase.Downloading;

    /// <summary>Gets the share of the download, in percent.</summary>
    public int Progress => (int)Math.Floor(_shown.Progress * 100);

    /// <summary>Gets the progress as text.</summary>
    public string ProgressText => _context.Formatter.Format(TextKey.UPDATE_DOWNLOADING, Progress.ToString(CultureInfo.CurrentCulture));

    /// <summary>Gets the status line, or null.</summary>
    public string? Status => StatusKey() is { } key ? Format(key) : null;

    /// <summary>Gets a value indicating whether a status line shows.</summary>
    public bool HasStatus => Status is not null;

    /// <summary>Gets a value indicating whether the status line reports a problem, so it shows with the alert icon.</summary>
    public bool StatusIsProblem => _shown.Problem != UpdateProblem.None;

    /// <summary>Gets a value indicating whether the status line says that Kynex is up to date, so it shows with the check icon.</summary>
    public bool StatusIsSuccess => _shown is { Phase: UpdatePhase.UpToDate, Problem: UpdateProblem.None };

    /// <summary>Reads the status of the updater again and shows each change.</summary>
    public void Refresh()
    {
        UpdateStatus status = _updater.Status;
        if (!Equals(status, _shown))
        {
            Show(status);
        }
    }

    private async Task CheckAsync()
    {
        Task check = _updater.CheckAsync(ScreenContext.NoCancel);
        Refresh();
        await check.ConfigureAwait(true);
        Refresh();
    }

    private async Task UpdateAsync()
    {
        Task update = _updater.UpdateAsync(ScreenContext.NoCancel);
        Refresh();
        await update.ConfigureAwait(true);
        Refresh();
    }

    private Task CancelAsync()
    {
        _updater.CancelDownload();
        return Task.CompletedTask;
    }

    private string? StatusKey()
    {
        return _shown.Problem == UpdateProblem.None ? PhaseKey(_shown.Phase) : ProblemKey(_shown.Problem);
    }

    private static string? PhaseKey(UpdatePhase phase)
    {
        return phase switch
        {
            UpdatePhase.Checking => TextKey.UPDATE_CHECKING,
            UpdatePhase.UpToDate => TextKey.UPDATE_UP_TO_DATE,
            UpdatePhase.Available => TextKey.UPDATE_AVAILABLE,
            UpdatePhase.Installing => TextKey.UPDATE_INSTALLING,
            UpdatePhase.Idle or UpdatePhase.Downloading => null,
            _ => null,
        };
    }

    private static string ProblemKey(UpdateProblem problem)
    {
        return problem switch
        {
            UpdateProblem.CheckFailed => TextKey.UPDATE_CHECK_FAILED,
            UpdateProblem.DownloadFailed => TextKey.UPDATE_DOWNLOAD_FAILED,
            UpdateProblem.FileMismatch => TextKey.UPDATE_FILE_MISMATCH,
            UpdateProblem.NotAnApk or UpdateProblem.WrongPackage or UpdateProblem.WrongVersion => TextKey.UPDATE_WRONG_FILE,
            UpdateProblem.WrongSigner => TextKey.UPDATE_WRONG_SIGNER,
            UpdateProblem.WorkoutOpen => TextKey.UPDATE_WORKOUT_OPEN,
            UpdateProblem.NeedsPermission => TextKey.UPDATE_NEEDS_PERMISSION,
            UpdateProblem.InstallFailed => TextKey.UPDATE_INSTALL_FAILED,
            UpdateProblem.InstallCancelled => TextKey.UPDATE_INSTALL_CANCELLED,
            UpdateProblem.None => TextKey.UPDATE_INSTALL_FAILED,
            _ => TextKey.UPDATE_INSTALL_FAILED,
        };
    }

    private string Format(string key)
    {
        return string.Equals(key, TextKey.UPDATE_AVAILABLE, StringComparison.Ordinal)
            ? _context.Formatter.Format(key, _shown.Offer!.Version.ToString())
            : _context.Formatter.Format(key);
    }

    private void Show(UpdateStatus status)
    {
        _shown = status;
        OnPropertyChanged(nameof(ShowsCheck));
        OnPropertyChanged(nameof(IsChecking));
        OnPropertyChanged(nameof(ShowsUpdate));
        OnPropertyChanged(nameof(UpdateLabel));
        OnPropertyChanged(nameof(ShowsProgress));
        OnPropertyChanged(nameof(Progress));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(HasStatus));
        OnPropertyChanged(nameof(StatusIsProblem));
        OnPropertyChanged(nameof(StatusIsSuccess));
        CheckCommand.RaiseCanExecuteChanged();
        UpdateCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
    }
}
