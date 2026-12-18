using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.Updates;

/// <summary>
/// The in-app updater (R20 to R22): the check, the download on request, the verification of the APK and the handoff to
/// the Android installer. One step runs at a time. <see cref="Status"/> is a snapshot that any thread can read.
/// </summary>
/// <param name="feed">Reads the latest release.</param>
/// <param name="downloader">Downloads the APK.</param>
/// <param name="device">The installed app, the APK file and the installer.</param>
/// <param name="workouts">Tells whether a workout is open.</param>
public sealed class Updater(IReleaseFeed feed, IApkDownloader downloader, IUpdateDevice device, IOpenWorkoutProbe workouts)
{
    private readonly IReleaseFeed _feed = feed ?? throw new ArgumentNullException(nameof(feed));
    private readonly IApkDownloader _downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
    private readonly IUpdateDevice _device = device ?? throw new ArgumentNullException(nameof(device));
    private readonly IOpenWorkoutProbe _workouts = workouts ?? throw new ArgumentNullException(nameof(workouts));
    private UpdateStatus _status = UpdateStatus.Initial;
    private InstalledApp? _installed;
    private CancellationTokenSource? _download;
    private int _launchChecked;
    private int _busy;
    private const int NO_SESSION = -1;
    private int _session = NO_SESSION;

    /// <summary>Occurs after each change of <see cref="Status"/>, on the thread of the change.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets what the updater shows now.</summary>
    public UpdateStatus Status => Volatile.Read(ref _status);

    /// <summary>Checks for an update at the launch, once per process. A failure shows nothing.</summary>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>A task that completes after the check.</returns>
    public Task CheckAtLaunchAsync(CancellationToken cancellationToken)
    {
        return Interlocked.Exchange(ref _launchChecked, 1) == 0 ? CheckAsync(userStarted: false, cancellationToken) : Task.CompletedTask;
    }

    /// <summary>Checks for an update at the request of the user. A failure says that Kynex could not check.</summary>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>A task that completes after the check.</returns>
    public Task CheckAsync(CancellationToken cancellationToken)
    {
        return CheckAsync(userStarted: true, cancellationToken);
    }

    /// <summary>
    /// Updates to the offered release: checks that no workout is open and that Kynex may ask to install, downloads the
    /// APK, verifies it, checks the workout again and gives it to the Android installer. A failed step deletes the file
    /// and offers the release again with the reason.
    /// </summary>
    /// <param name="cancellationToken">Cancels the update.</param>
    /// <returns>A task that completes when the installer has the APK or a step failed.</returns>
    public async Task UpdateAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        try
        {
            if (Status is not { HasOffer: true, Offer: { } offer } || _installed is not { } installed)
            {
                return;
            }

            UpdateProblem problem = await PrepareAsync(cancellationToken).ConfigureAwait(false);
            if (problem == UpdateProblem.None)
            {
                problem = await DownloadAndInstallAsync(offer, installed, cancellationToken).ConfigureAwait(false);
            }

            UpdatePhase phase = Status.Phase;
            if (problem == UpdateProblem.None && phase == UpdatePhase.Installing)
            {
                return;
            }

            DeleteApk();

            // An installer result that came before the handoff returned already offers the release with its reason.
            if (problem != UpdateProblem.None || phase != UpdatePhase.Available)
            {
                Set(new UpdateStatus(UpdatePhase.Available, offer, 0, problem));
            }
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    /// <summary>Cancels the download that runs. The release stays offered.</summary>
    public void CancelDownload()
    {
        try
        {
            Volatile.Read(ref _download)?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The download ended at the same moment.
        }
    }

    /// <summary>
    /// Checks again, just before Android asks the user, that no workout is open. The installer copied the APK after the
    /// last check, and the user can start a workout in that time. A session that is not the current one may not ask.
    /// </summary>
    /// <param name="session">The installer session that wants to ask.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>True when Android may ask the user to install.</returns>
    public async Task<bool> MayConfirmInstallAsync(int session, CancellationToken cancellationToken)
    {
        if (!IsCurrent(session))
        {
            return false;
        }

        if (!await IsWorkoutOpenAsync(cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        EndSession(session, UpdateProblem.WorkoutOpen);
        return false;
    }

    /// <summary>
    /// Takes the result of an installer session that ended without the update. A success replaces the app instead. The
    /// result of a session that already ended, or of an earlier one, changes nothing.
    /// </summary>
    /// <param name="session">The installer session.</param>
    /// <param name="cancelled">True when the user cancelled the installer.</param>
    public void OnInstallerFinished(int session, bool cancelled)
    {
        EndSession(session, cancelled ? UpdateProblem.InstallCancelled : UpdateProblem.InstallFailed);
    }

    private bool IsCurrent(int session)
    {
        return session != NO_SESSION && Volatile.Read(ref _session) == session && Status.Phase == UpdatePhase.Installing;
    }

    private void EndSession(int session, UpdateProblem problem)
    {
        if (Interlocked.CompareExchange(ref _session, NO_SESSION, session) != session || session == NO_SESSION)
        {
            return;
        }

        UpdateStatus status = Status;
        if (status is { Phase: UpdatePhase.Installing, Offer: { } offer })
        {
            Set(new UpdateStatus(UpdatePhase.Available, offer, 0, problem));
        }
    }

    private async Task CheckAsync(bool userStarted, CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        try
        {
            UpdateStatus before = Status;
            if (before.Phase is UpdatePhase.Installing)
            {
                return;
            }

            Set(UpdateStatus.Initial with { Phase = UpdatePhase.Checking });
            _installed ??= _device.ReadInstalled();
            UpdateStatus after = _installed is { } installed
                ? await ReadOfferAsync(installed, cancellationToken).ConfigureAwait(false)
                : UpdateStatus.Initial;
            if (after.Phase != UpdatePhase.Idle)
            {
                Set(after);
            }
            else if (userStarted)
            {
                Set(after with { Problem = UpdateProblem.CheckFailed });
            }
            else
            {
                Set(before with { Problem = UpdateProblem.None });
            }
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private async Task<UpdateStatus> ReadOfferAsync(InstalledApp installed, CancellationToken cancellationToken)
    {
        PublishedRelease? release;
        try
        {
            release = await _feed.GetLatestAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (UpdateSourceException)
        {
            return UpdateStatus.Initial;
        }

        UpdateOffer? offer = release is null ? null : UpdateOffers.Choose(release, installed.VersionCode);
        return offer is null
            ? UpdateStatus.Initial with { Phase = UpdatePhase.UpToDate }
            : new UpdateStatus(UpdatePhase.Available, offer, 0, UpdateProblem.None);
    }

    private async Task<UpdateProblem> PrepareAsync(CancellationToken cancellationToken)
    {
        if (await IsWorkoutOpenAsync(cancellationToken).ConfigureAwait(false))
        {
            return UpdateProblem.WorkoutOpen;
        }

        if (!_device.CanRequestInstalls)
        {
            _device.OpenInstallSettings();
            return UpdateProblem.NeedsPermission;
        }

        return UpdateProblem.None;
    }

    private async Task<UpdateProblem> DownloadAndInstallAsync(UpdateOffer offer, InstalledApp installed, CancellationToken cancellationToken)
    {
        Set(new UpdateStatus(UpdatePhase.Downloading, offer, 0, UpdateProblem.None));

        // Cancel shows until the handoff, so it stops the download, the verification and the workout check.
        using CancellationTokenSource download = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Volatile.Write(ref _download, download);
        try
        {
            UpdateProblem problem = await DownloadAndVerifyAsync(offer, installed, download.Token).ConfigureAwait(false);
            if (problem != UpdateProblem.None)
            {
                return problem;
            }

            download.Token.ThrowIfCancellationRequested();
            Set(new UpdateStatus(UpdatePhase.Installing, offer, 1, UpdateProblem.None));
        }
        catch (OperationCanceledException) when (download.IsCancellationRequested)
        {
            return UpdateProblem.None;
        }
        finally
        {
            Volatile.Write(ref _download, null);
        }

        if (await _device.InstallAsync(_device.ApkPath, session => Volatile.Write(ref _session, session), cancellationToken).ConfigureAwait(false))
        {
            return UpdateProblem.None;
        }

        Volatile.Write(ref _session, NO_SESSION);
        return UpdateProblem.InstallFailed;
    }

    private async Task<UpdateProblem> DownloadAndVerifyAsync(UpdateOffer offer, InstalledApp installed, CancellationToken cancellationToken)
    {
        DownloadOutcome outcome = await _downloader.DownloadAsync(offer.Apk, _device.ApkPath, new DownloadProgress(this, offer), cancellationToken).ConfigureAwait(false);
        if (outcome != DownloadOutcome.Done)
        {
            return outcome == DownloadOutcome.Mismatch ? UpdateProblem.FileMismatch : UpdateProblem.DownloadFailed;
        }

        UpdateProblem problem = ApkCheck.Verify(await _device.InspectAsync(_device.ApkPath, cancellationToken).ConfigureAwait(false), installed, offer);
        if (problem != UpdateProblem.None)
        {
            return problem;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return await IsWorkoutOpenAsync(cancellationToken).ConfigureAwait(false) ? UpdateProblem.WorkoutOpen : UpdateProblem.None;
    }

    private async Task<bool> IsWorkoutOpenAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _workouts.IsWorkoutOpenAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (WorkoutStoreException)
        {
            // Without an answer, Kynex assumes an open workout, so an install never ends one.
            return true;
        }
    }

    private void DeleteApk()
    {
        try
        {
            File.Delete(_device.ApkPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The next download replaces the file.
        }
    }

    private void Set(UpdateStatus status)
    {
        Volatile.Write(ref _status, status);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Puts the share of the download into the status, while the download runs.</summary>
    /// <param name="updater">The updater.</param>
    /// <param name="offer">The release that downloads.</param>
    private sealed class DownloadProgress(Updater updater, UpdateOffer offer) : IProgress<double>
    {
        public void Report(double value)
        {
            if (updater.Status.Phase == UpdatePhase.Downloading)
            {
                updater.Set(new UpdateStatus(UpdatePhase.Downloading, offer, Math.Clamp(value, 0, 1), UpdateProblem.None));
            }
        }
    }
}
