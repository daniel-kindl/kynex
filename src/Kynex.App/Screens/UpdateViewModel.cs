using System.Globalization;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Updates;

namespace Kynex.App.Screens;

/// <summary>
/// The update screen (R-045, R-046): the result of the last check, the release notes, the download with its progress,
/// cancel and retry, and the choice of the optional notification. Only the Download tap asks for a download (AC-045).
/// The screen reads the state of the updater on each tick.
/// </summary>
internal sealed class UpdateViewModel : Screen
{
    private const double BYTES_PER_MEGABYTE = 1_000_000;

    private UpdateSnapshot _snapshot = UpdateSnapshot.Initial;

    /// <summary>Initializes a new instance of the <see cref="UpdateViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public UpdateViewModel(ScreenContext context)
        : base(context)
    {
        BackCommand = CreateBackCommand();
        CheckCommand = new AsyncCommand(CheckAsync, CanCheck);
        DownloadCommand = new AsyncCommand(DownloadAsync, () => CanDownload);
        CancelCommand = new AsyncCommand(CancelAsync, () => CanCancel || CanDelete);
        NotificationsOnCommand = new AsyncCommand(() => SetNotificationsAsync(enabled: true));
        NotificationsOffCommand = new AsyncCommand(() => SetNotificationsAsync(enabled: false));
    }

    /// <summary>Gets the command that goes back.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the command that runs a manual check.</summary>
    public AsyncCommand CheckCommand { get; }

    /// <summary>Gets the command that asks for the download of the offered release.</summary>
    public AsyncCommand DownloadCommand { get; }

    /// <summary>Gets the command that cancels the download, or deletes the downloaded APK.</summary>
    public AsyncCommand CancelCommand { get; }

    /// <summary>Gets the command that turns the notification on.</summary>
    public AsyncCommand NotificationsOnCommand { get; }

    /// <summary>Gets the command that turns the notification off.</summary>
    public AsyncCommand NotificationsOffCommand { get; }

    /// <summary>Gets the result of the last check.</summary>
    public string StatusText => _snapshot switch
    {
        { IsChecking: true } => Text(TextKey.UPDATE_CHECKING),
        { Candidate: { } candidate } => Context.Formatter.Format(TextKey.UPDATE_AVAILABLE, candidate.Manifest.Version.ToString()),
        { Status: null } => Text(TextKey.UPDATE_NOT_CHECKED),
        { Status.Outcome: UpdateCheckOutcome.NotConfigured } => Text(TextKey.UPDATE_NOT_CONFIGURED),
        { Status.Outcome: UpdateCheckOutcome.Completed } => Text(TextKey.UPDATE_CURRENT),
        _ => Text(TextKey.UPDATE_CHECK_FAILED),
    };

    /// <summary>Gets a value indicating whether a newer version is offered.</summary>
    public bool HasCandidate => _snapshot.Candidate is not null;

    /// <summary>Gets the release notes as plain text, or the no-notes text.</summary>
    public string NotesText => _snapshot.Candidate is { Notes: { Length: > 0 } notes } ? notes : Text(TextKey.UPDATE_NO_NOTES);

    /// <summary>Gets the label of the download action, with the size.</summary>
    public string DownloadText => _snapshot.Candidate is { } candidate
        ? Context.Formatter.Format(TextKey.UPDATE_DOWNLOAD, Megabytes(candidate.Manifest.ApkSize, CultureInfo.CurrentCulture))
        : string.Empty;

    /// <summary>
    /// Gets a value indicating whether the user can ask for the download: a release is offered, and no download waits,
    /// runs or is ready. After an interruption, the request resumes the partial file, for example after a restart.
    /// </summary>
    public bool CanDownload => HasCandidate && _snapshot.Phase is UpdatePhase.Idle or UpdatePhase.Failed or UpdatePhase.Interrupted;

    /// <summary>Gets a value indicating whether the download waits for Android to start it.</summary>
    public bool IsWaiting => _snapshot.Phase == UpdatePhase.Waiting;

    /// <summary>Gets a value indicating whether the transfer runs.</summary>
    public bool IsDownloading => _snapshot.Phase == UpdatePhase.Downloading;

    /// <summary>Gets a value indicating whether Android stopped the transfer. It continues later.</summary>
    public bool IsInterrupted => _snapshot.Phase == UpdatePhase.Interrupted;

    /// <summary>Gets a value indicating whether the verified APK is pending.</summary>
    public bool IsReady => _snapshot.Phase == UpdatePhase.Ready;

    /// <summary>Gets the progress from 0 to 100.</summary>
    public double ProgressValue => _snapshot.Progress is { Total: > 0 } progress ? 100.0 * progress.Bytes / progress.Total : 0;

    /// <summary>Gets the measured progress as text.</summary>
    public string ProgressText => _snapshot.Progress is { } progress
        ? Context.Formatter.Format(TextKey.UPDATE_PROGRESS, Megabytes(progress.Bytes, CultureInfo.CurrentCulture), Megabytes(progress.Total, CultureInfo.CurrentCulture))
        : string.Empty;

    /// <summary>Gets a value indicating whether a download waits, runs or stopped, so the user can cancel it.</summary>
    public bool CanCancel => IsWaiting || IsDownloading || IsInterrupted;

    /// <summary>Gets a value indicating whether a verified APK is pending, so the user can delete it.</summary>
    public bool CanDelete => IsReady;

    /// <summary>Gets a value indicating whether the last download did not start or did not complete.</summary>
    public bool HasFailure => _snapshot.Phase == UpdatePhase.Failed && _snapshot.Failure != DownloadFailure.None;

    /// <summary>Gets why the last download failed and what to do.</summary>
    public string FailureText => HasFailure ? Text(FailureKey(_snapshot.Failure)) : string.Empty;

    /// <summary>Gets a value indicating whether the notification about a new version is on.</summary>
    public bool NotificationsOn => _snapshot.Preferences.NotificationsEnabled;

    /// <summary>Gets a value indicating whether the notification about a new version is off.</summary>
    public bool NotificationsOff => !NotificationsOn;

    /// <summary>Formats a size in megabytes with one decimal.</summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <param name="culture">The culture for the number.</param>
    /// <returns>For example "12.3".</returns>
    public static string Megabytes(long bytes, CultureInfo culture)
    {
        return (bytes / BYTES_PER_MEGABYTE).ToString("0.0", culture);
    }

    /// <inheritdoc/>
    public override Task ActivateAsync()
    {
        Refresh(force: true);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override void Tick()
    {
        Refresh(force: false);
    }

    private static string FailureKey(DownloadFailure failure)
    {
        return failure switch
        {
            DownloadFailure.LowStorage => TextKey.UPDATE_FAILED_STORAGE,
            DownloadFailure.RateLimited => TextKey.UPDATE_FAILED_RATE,
            DownloadFailure.ClientError or DownloadFailure.InvalidResponse => TextKey.UPDATE_FAILED_SOURCE,
            DownloadFailure.SizeMismatch or DownloadFailure.HashMismatch => TextKey.UPDATE_FAILED_MISMATCH,
            DownloadFailure.StorageFailed => TextKey.UPDATE_FAILED_SAVE,
            DownloadFailure.NotConfigured => TextKey.UPDATE_NOT_CONFIGURED,
            DownloadFailure.NoCandidate => TextKey.UPDATE_FAILED_GONE,
            DownloadFailure.RevocationNotFresh or DownloadFailure.CheckFailed => TextKey.UPDATE_FAILED_UNCONFIRMED,
            DownloadFailure.CandidateChanged => TextKey.UPDATE_FAILED_CHANGED,
            DownloadFailure.NotScheduled => TextKey.UPDATE_FAILED_NOT_STARTED,
            DownloadFailure.None or DownloadFailure.Offline or DownloadFailure.ServerError => TextKey.UPDATE_FAILED_NETWORK,
            _ => TextKey.UPDATE_FAILED_NETWORK,
        };
    }

    private string Text(string key)
    {
        return Context.Formatter.Format(key);
    }

    private bool CanCheck()
    {
        return Context.Services.Updates is not null && !_snapshot.IsChecking && !IsWaiting && !IsDownloading;
    }

    private async Task CheckAsync()
    {
        if (Context.Services.Updates is { } updates)
        {
            _ = await updates.CheckAsync(UpdateCheckTrigger.Manual, ScreenContext.NoCancel).ConfigureAwait(true);
            Refresh(force: false);
        }
    }

    private async Task DownloadAsync()
    {
        if (Context.Services.Updates is { } updates && _snapshot.Candidate is { } candidate)
        {
            _ = await updates.RequestDownloadAsync(candidate, ScreenContext.NoCancel).ConfigureAwait(true);
            Refresh(force: false);
        }
    }

    private async Task CancelAsync()
    {
        if (Context.Services.Updates is { } updates)
        {
            await updates.CancelDownloadAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            Refresh(force: false);
        }
    }

    private async Task SetNotificationsAsync(bool enabled)
    {
        if (Context.Services.Updates is { } updates)
        {
            await updates.SetNotificationsAsync(enabled, ScreenContext.NoCancel).ConfigureAwait(true);
            Refresh(force: false);
        }
    }

    private void Refresh(bool force)
    {
        UpdateSnapshot snapshot = Context.Services.Updates?.Snapshot ?? UpdateSnapshot.Initial;
        if (!force && ReferenceEquals(snapshot, _snapshot))
        {
            return;
        }

        _snapshot = snapshot;
        OnPropertyChanged(string.Empty);
        CheckCommand.RaiseCanExecuteChanged();
        DownloadCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
    }
}
