using System.Globalization;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Updates;

namespace Kynex.App.Screens;

/// <summary>
/// The update screen (R-045, R-046, R-048, R-049): the result of the last check, the release notes, the download with
/// its progress, cancel and retry, the installation, and the choice of the optional notification. Only the Download tap
/// asks for a download (AC-045), and only the Install tap asks for the installation. During an open workout, Install is
/// not available (AC-049). The screen reads the state of the updater on each tick.
/// </summary>
internal sealed class UpdateViewModel : Screen
{
    private const double BYTES_PER_MEGABYTE = 1_000_000;

    private UpdateSnapshot _snapshot = UpdateSnapshot.Initial;
    private bool _hasOpenWorkout;

    /// <summary>Initializes a new instance of the <see cref="UpdateViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public UpdateViewModel(ScreenContext context)
        : base(context)
    {
        BackCommand = CreateBackCommand();
        CheckCommand = new AsyncCommand(CheckAsync, CanCheck);
        DownloadCommand = new AsyncCommand(DownloadAsync, () => CanDownload);
        CancelCommand = new AsyncCommand(CancelAsync, () => CanCancel || CanDelete);
        InstallCommand = new AsyncCommand(InstallAsync, () => CanInstall);
        InstallSettingsCommand = new AsyncCommand(OpenInstallSettingsAsync);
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

    /// <summary>Gets the command that runs the checks before the installation and hands the APK to Android.</summary>
    public AsyncCommand InstallCommand { get; }

    /// <summary>Gets the command that opens the Android setting that allows Kynex to install apps.</summary>
    public AsyncCommand InstallSettingsCommand { get; }

    /// <summary>Gets the command that turns the notification on.</summary>
    public AsyncCommand NotificationsOnCommand { get; }

    /// <summary>Gets the command that turns the notification off.</summary>
    public AsyncCommand NotificationsOffCommand { get; }

    /// <summary>Gets the result of the last check.</summary>
    public string StatusText => _snapshot switch
    {
        { IsChecking: true } => Text(TextKey.UPDATE_CHECKING),
        { Status.InstalledRevoked: true, Candidate: { } offer } => Context.Formatter.Format(TextKey.UPDATE_INSTALLED_REVOKED_OFFER, offer.Manifest.Version.ToString()),
        { Status.InstalledRevoked: true } => Text(TextKey.UPDATE_INSTALLED_REVOKED),
        { Candidate: { } candidate } => Context.Formatter.Format(TextKey.UPDATE_AVAILABLE, candidate.Manifest.Version.ToString()),
        { Status: null } => Text(TextKey.UPDATE_NOT_CHECKED),
        { Status.Outcome: UpdateCheckOutcome.NotConfigured } => Text(TextKey.UPDATE_NOT_CONFIGURED),
        { Status.Outcome: UpdateCheckOutcome.Completed } => Text(TextKey.UPDATE_CURRENT),
        { Status: { Outcome: UpdateCheckOutcome.NotDue, LastCheckFailed: false } } => Text(TextKey.UPDATE_CURRENT),
        { Status.Outcome: UpdateCheckOutcome.RateLimited } or { Status: { Outcome: UpdateCheckOutcome.Failed, Failure: RetryCategory.RateLimited } } => Text(TextKey.UPDATE_CHECK_LIMITED),
        _ => Text(TextKey.UPDATE_CHECK_FAILED),
    };

    /// <summary>Gets a value indicating whether the status says that Kynex is up to date. It shows a check icon.</summary>
    public bool IsStatusGood => StatusKind == CheckStatusKind.Good;

    /// <summary>
    /// Gets a value indicating whether the check failed, GitHub limits the checks, or the installed version is withdrawn.
    /// It shows a warning icon (AC-059, AC-053).
    /// </summary>
    public bool IsStatusAttention => StatusKind == CheckStatusKind.Attention;

    /// <summary>Gets a value indicating whether the status is neutral, for example during a check. It shows a timer icon.</summary>
    public bool IsStatusNeutral => StatusKind == CheckStatusKind.Neutral;

    private CheckStatusKind StatusKind => _snapshot switch
    {
        { IsChecking: true } => CheckStatusKind.Neutral,
        { Status.InstalledRevoked: true } => CheckStatusKind.Attention,
        { Candidate: not null } or { Status: null } => CheckStatusKind.Neutral,
        { Status.Outcome: UpdateCheckOutcome.NotConfigured } => CheckStatusKind.Neutral,
        { Status.Outcome: UpdateCheckOutcome.Completed } => CheckStatusKind.Good,
        { Status: { Outcome: UpdateCheckOutcome.NotDue, LastCheckFailed: false } } => CheckStatusKind.Good,
        _ => CheckStatusKind.Attention,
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

    /// <summary>Gets a value indicating whether a verified APK is pending and no installation step runs, so the user can delete it.</summary>
    public bool CanDelete => IsReady && _snapshot.Install == InstallPhase.Idle;

    /// <summary>Gets a value indicating whether the user can install the pending APK: no workout is open and no installation step runs.</summary>
    public bool CanInstall => IsReady && !_hasOpenWorkout && _snapshot.Install == InstallPhase.Idle;

    /// <summary>
    /// Gets a value indicating whether Install shows. When Android needs the install permission first, Open settings is
    /// the one primary action, so Install hides.
    /// </summary>
    public bool ShowsInstall => CanInstall && !NeedsInstallPermission;

    /// <summary>Gets a value indicating whether a workout is open, so the pending APK waits (AC-049).</summary>
    public bool IsInstallBlocked => IsReady && _hasOpenWorkout && _snapshot.Install == InstallPhase.Idle;

    /// <summary>Gets a value indicating whether Kynex runs the checks before the installation.</summary>
    public bool IsInstallChecking => _snapshot.Install == InstallPhase.Checking;

    /// <summary>Gets a value indicating whether the Android installer has the APK and asks the user.</summary>
    public bool IsHandedOff => _snapshot.Install == InstallPhase.HandedOff;

    /// <summary>Gets a value indicating whether Android does not allow Kynex to install apps (AC-048).</summary>
    public bool NeedsInstallPermission => IsReady && _snapshot.Install == InstallPhase.Idle && _snapshot.InstallFailure == InstallFailure.PermissionNeeded;

    /// <summary>Gets a value indicating whether the last installation did not start or did not complete, for another reason than the permission.</summary>
    public bool HasInstallFailure => _snapshot.Install == InstallPhase.Idle
        && _snapshot.InstallFailure is not InstallFailure.None and not InstallFailure.PermissionNeeded;

    /// <summary>Gets why the last installation did not start or did not complete, and what to do.</summary>
    public string InstallFailureText => HasInstallFailure ? Text(InstallFailureKey(_snapshot.InstallFailure)) : string.Empty;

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
    public override async Task ActivateAsync()
    {
        // A workout can open or close only on another screen, so the screen reads it when it shows.
        _hasOpenWorkout = await Context.Services.Sessions.FindOpenAsync(ScreenContext.NoCancel).ConfigureAwait(true) is not null;
        Refresh(force: true);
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

    private static string InstallFailureKey(InstallFailure failure)
    {
        return failure switch
        {
            InstallFailure.WorkoutOpen => TextKey.UPDATE_INSTALL_BLOCKED,
            InstallFailure.Cancelled => TextKey.UPDATE_INSTALL_CANCELLED,
            InstallFailure.InstallerFailed => TextKey.UPDATE_INSTALL_FAILED,
            InstallFailure.LowStorage => TextKey.UPDATE_INSTALL_STORAGE,
            InstallFailure.RevocationNotFresh or InstallFailure.CheckFailed => TextKey.UPDATE_FAILED_UNCONFIRMED,
            InstallFailure.NotConfigured => TextKey.UPDATE_NOT_CONFIGURED,
            InstallFailure.NoCandidate => TextKey.UPDATE_FAILED_GONE,
            InstallFailure.CandidateChanged => TextKey.UPDATE_FAILED_CHANGED,
            InstallFailure.FileChanged or InstallFailure.ApkUnreadable or InstallFailure.PackageMismatch
                or InstallFailure.VersionMismatch or InstallFailure.SignerMismatch => TextKey.UPDATE_INSTALL_REJECTED,
            InstallFailure.None or InstallFailure.NotAvailable or InstallFailure.NotReady or InstallFailure.StorageFailed
                or InstallFailure.PermissionNeeded => TextKey.UPDATE_INSTALL_UNAVAILABLE,
            _ => TextKey.UPDATE_INSTALL_UNAVAILABLE,
        };
    }

    private string Text(string key)
    {
        return Context.Formatter.Format(key);
    }

    private bool CanCheck()
    {
        return Context.Services.Updates is not null && !_snapshot.IsChecking && !IsWaiting && !IsDownloading && !IsInstallChecking;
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

    private async Task InstallAsync()
    {
        if (Context.Services.Updates is { } updates)
        {
            _ = await updates.InstallAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            Refresh(force: false);
        }
    }

    private Task OpenInstallSettingsAsync()
    {
        Context.Services.Updates?.OpenInstallSettings();
        return Task.CompletedTask;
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
        InstallCommand.RaiseCanExecuteChanged();
    }

    private enum CheckStatusKind
    {
        Neutral = 0,
        Good = 1,
        Attention = 2,
    }
}
