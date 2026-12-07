using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>
/// The updater of the app (R-045, R-046): it runs the update checks, keeps the banner state and the preferences, and
/// downloads an APK only after the user asked for it. An update check never starts a download (AC-045). A request
/// stores the consent for one release and schedules the transfer. The transfer first runs a manual check. It downloads
/// only when that check confirms a fresh revocation ledger online and offers the same release (UPD-F05). After each
/// check, Kynex removes the download files that it must not keep. A check or a start never waits for a transfer. The
/// center reads the preferences once per process and changes them one at a time, so that no change is lost. A store
/// failure never stops the app. The center owns the checker and the downloader.
/// </summary>
/// <param name="checker">The update checker.</param>
/// <param name="downloader">The downloader.</param>
/// <param name="preferences">The preference store.</param>
/// <param name="scheduler">Schedules the background transfer.</param>
/// <param name="notifier">Posts the optional notification.</param>
/// <param name="listener">The receiver of the diagnostic events.</param>
/// <param name="installed">Gives the installed app and the device.</param>
public sealed class UpdateCenter(
    UpdateChecker checker,
    UpdateDownloader downloader,
    IUpdatePreferencesStore preferences,
    IUpdateTransferScheduler scheduler,
    IUpdateNotifier notifier,
    IUpdateDownloadListener listener,
    Func<CancellationToken, Task<InstalledRelease>> installed) : IUpdateCenter, IDisposable
{
    private readonly UpdateChecker _checker = checker ?? throw new ArgumentNullException(nameof(checker));
    private readonly UpdateDownloader _downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
    private readonly IUpdatePreferencesStore _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
    private readonly IUpdateTransferScheduler _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
    private readonly IUpdateNotifier _notifier = notifier ?? throw new ArgumentNullException(nameof(notifier));
    private readonly IUpdateDownloadListener _listener = listener ?? throw new ArgumentNullException(nameof(listener));
    private readonly Func<CancellationToken, Task<InstalledRelease>> _installed = installed ?? throw new ArgumentNullException(nameof(installed));
    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _preferencesGate = new(1, 1);
    private bool _preferencesLoaded;
    private UpdateSnapshot _snapshot = UpdateSnapshot.Initial;
    private CancellationTokenSource? _transfer;
    private int _generation;

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <summary>Gets or sets the parts of the host that the installation needs, or null when this build cannot install.</summary>
    public InstallPorts? Installation { get; set; }

    /// <inheritdoc/>
    public UpdateSnapshot Snapshot
    {
        get
        {
            lock (_lock)
            {
                return _snapshot;
            }
        }
    }

    /// <summary>
    /// Reads the preferences and the stored download, removes the files that Kynex must not keep, recovers a download that
    /// the user asked for and that no run works on, and runs a scheduled check.
    /// </summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes after the check.</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _ = await EnsurePreferencesAsync(cancellationToken).ConfigureAwait(false);
        InstalledRelease device = await _installed(cancellationToken).ConfigureAwait(false);
        (bool ran, DownloadRecord? kept) = await TryCleanUpAsync(status: null, device, cancellationToken).ConfigureAwait(false);
        if (ran)
        {
            Publish(snapshot => snapshot with { Download = kept, Phase = PhaseAtStart(snapshot.Phase, kept) });
        }


        await RecoverAsync(cancellationToken).ConfigureAwait(false);
        _ = await CheckAsync(UpdateCheckTrigger.Scheduled, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<UpdateStatus> CheckAsync(UpdateCheckTrigger trigger, CancellationToken cancellationToken)
    {
        UpdateStatus status = await RunCheckAsync(trigger, cancellationToken).ConfigureAwait(false);
        await NotifyAsync(cancellationToken).ConfigureAwait(false);
        return status;
    }

    /// <inheritdoc/>
    public Task DismissBannerAsync(CancellationToken cancellationToken)
    {
        string? version = Snapshot.Candidate?.Manifest.Version.ToString();
        return version is null
            ? Task.CompletedTask
            : ChangePreferencesAsync(current => current with { DismissedVersion = version }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task SetNotificationsAsync(bool enabled, CancellationToken cancellationToken)
    {
        if (enabled)
        {
            _notifier.RequestAccess();
        }

        return ChangePreferencesAsync(current => current with { NotificationsEnabled = enabled }, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> RequestDownloadAsync(UpdateCandidate chosen, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        _ = Interlocked.Increment(ref _generation);
        await ChangePreferencesAsync(
            current => current with { ConsentedDigest = chosen.Manifest.Digest, ConsentedTag = chosen.Manifest.Tag },
            cancellationToken).ConfigureAwait(false);
        Publish(snapshot => snapshot with { Phase = UpdatePhase.Waiting, Failure = DownloadFailure.None, Progress = null, InstallFailure = InstallFailure.None });
        if (_scheduler.Schedule(chosen.Manifest.ApkSize))
        {
            return true;
        }

        await RefuseAsync(chosen.Manifest.Tag, DownloadFailure.NotScheduled, cancellationToken).ConfigureAwait(false);
        return false;
    }

    /// <summary>
    /// Runs the transfer that the user asked for: a manual check, the freshness gate, then the download. The host calls it
    /// from the background job. A stop of the token keeps the partial file and the consent, so that the job can resume.
    /// </summary>
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>The result, or null when the user asked for no download.</returns>
    public async Task<DownloadResult?> RunTransferAsync(CancellationToken cancellationToken)
    {
        UpdatePreferences stored = await EnsurePreferencesAsync(cancellationToken).ConfigureAwait(false);
        if (stored.ConsentedDigest is not { } digest)
        {
            return null;
        }

        int generation = Volatile.Read(ref _generation);
        using CancellationTokenSource transfer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Interlocked.Exchange(ref _transfer, transfer)?.Dispose();
        Publish(snapshot => snapshot with { Phase = UpdatePhase.Waiting, Failure = DownloadFailure.None });
        try
        {
            return await TransferAsync(digest, stored.ConsentedTag, generation, transfer.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (transfer.IsCancellationRequested)
        {
            DownloadResult interrupted = new(DownloadOutcome.Interrupted, DownloadFailure.None, Snapshot.Download?.PartialBytes ?? 0);
            PublishIfCurrent(generation, snapshot => snapshot with { Phase = UpdatePhase.Interrupted });
            return interrupted;
        }
        finally
        {
            _ = Interlocked.CompareExchange(ref _transfer, value: null, comparand: transfer);
        }
    }

    /// <summary>
    /// Runs the checks before the installation (R-043, R-048, R-049, UPD-001 step 7), in this order: a verified APK is
    /// pending, no workout is open, a manual check confirms a fresh ledger online and offers the same release, the file
    /// still has the size and the SHA-256 of the manifest, the APK agrees with the manifest, the free space holds the APK
    /// and the recovery snapshot of the update, and Android allows Kynex to install apps. Then it checks the open workout
    /// again and hands the APK to the Android installer. A failed check changes nothing, except that a revoked, obsolete
    /// or changed file is removed.
    /// </summary>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns>None when the installer has the APK, or why Kynex did not hand it over.</returns>
    public async Task<InstallFailure> InstallAsync(CancellationToken cancellationToken)
    {
        InstallPorts? ports = Installation;
        DownloadRecord? pending = Snapshot.Download;
        if (ports is null)
        {
            return FailInstall(pending?.Tag, InstallFailure.NotAvailable);
        }

        if (pending is not { IsVerified: true })
        {
            return FailInstall(pending?.Tag, InstallFailure.NotReady);
        }

        if (await ports.Workouts.HasOpenWorkoutAsync(cancellationToken).ConfigureAwait(false))
        {
            return FailInstall(pending.Tag, InstallFailure.WorkoutOpen);
        }

        Publish(snapshot => snapshot with { Install = InstallPhase.Checking, InstallFailure = InstallFailure.None });
        try
        {
            InstallFailure failure = await GuardAsync(ports, pending, cancellationToken).ConfigureAwait(false);
            if (failure == InstallFailure.None && !await ports.Installer.InstallPendingAsync(cancellationToken).ConfigureAwait(false))
            {
                failure = InstallFailure.InstallerFailed;
            }

            if (failure != InstallFailure.None)
            {
                return FailInstall(pending.Tag, failure);
            }
        }
        catch (UpdateDownloadStoreException)
        {
            return FailInstall(pending.Tag, InstallFailure.StorageFailed);
        }
        catch (OperationCanceledException)
        {
            Publish(snapshot => snapshot with { Install = InstallPhase.Idle });
            throw;
        }

        _listener.OnInstallHandedOff(pending.Tag);
        Publish(snapshot => snapshot with { Install = InstallPhase.HandedOff });
        return InstallFailure.None;
    }

    /// <summary>
    /// Checks the open workout again just before Android asks the user to confirm the installation (R-049). The
    /// installer session takes time to copy the APK, and the user can start a workout in that time. When a workout is open,
    /// the installation stops, and the pending APK stays.
    /// </summary>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>True when Android can ask the user to confirm.</returns>
    public async Task<bool> MayConfirmInstallAsync(CancellationToken cancellationToken)
    {
        if (Installation is not { } ports)
        {
            return false;
        }

        if (await ports.Workouts.HasOpenWorkoutAsync(cancellationToken).ConfigureAwait(false))
        {
            _ = FailInstall(Snapshot.Download?.Tag, InstallFailure.WorkoutOpen);
            return false;
        }

        return true;
    }

    /// <inheritdoc/>
    public void OpenInstallSettings()
    {
        Installation?.Installer.OpenInstallSettings();
    }

    /// <summary>
    /// Takes the answer of the Android installer when it did not replace the app. The pending APK stays, and the user can
    /// try again.
    /// </summary>
    /// <param name="outcome">The answer.</param>
    /// <remarks>
    /// Only an answer after a handoff counts. When Kynex abandons a session, for example because a workout opened,
    /// Android also reports an abort. That answer must not replace the reason that Kynex showed.
    /// </remarks>
    public void OnInstallerFinished(InstallerOutcome outcome)
    {
        if (Snapshot.Install != InstallPhase.HandedOff)
        {
            return;
        }

        InstallFailure failure = outcome == InstallerOutcome.Cancelled ? InstallFailure.Cancelled : InstallFailure.InstallerFailed;
        _ = FailInstall(Snapshot.Download?.Tag, failure);
    }

    /// <inheritdoc/>
    public async Task CancelDownloadAsync(CancellationToken cancellationToken)
    {
        _ = Interlocked.Increment(ref _generation);
        _scheduler.Cancel();
        await CancelTransferAsync().ConfigureAwait(false);
        try
        {
            _ = await _downloader.DiscardAsync(CleanupReason.Cancelled, cancellationToken).ConfigureAwait(false);
        }
        catch (UpdateDownloadStoreException)
        {
            // The next cleanup removes the files.
        }

        await ChangePreferencesAsync(current => current with { ConsentedDigest = null, ConsentedTag = null }, cancellationToken).ConfigureAwait(false);
        Publish(snapshot => snapshot with { Phase = UpdatePhase.Idle, Failure = DownloadFailure.None, Progress = null, Download = null });
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Interlocked.Exchange(ref _transfer, value: null)?.Dispose();
        _preferencesGate.Dispose();
        _checker.Dispose();
        _downloader.Dispose();
    }

    private static DownloadFailure Gate(UpdateStatus status, string digest)
    {
        return status switch
        {
            { Outcome: UpdateCheckOutcome.NotConfigured } => DownloadFailure.NotConfigured,
            { Outcome: not UpdateCheckOutcome.Completed } => DownloadFailure.CheckFailed,
            { Revocation: not RevocationState.Fresh } or { IsCached: true } => DownloadFailure.RevocationNotFresh,
            { Candidate: null } => DownloadFailure.NoCandidate,
            _ when !string.Equals(status.Candidate.Manifest.Digest, digest, StringComparison.Ordinal) => DownloadFailure.CandidateChanged,
            _ => DownloadFailure.None,
        };
    }

    private static InstallFailure InstallGate(UpdateStatus status, string digest)
    {
        return Gate(status, digest) switch
        {
            DownloadFailure.None => InstallFailure.None,
            DownloadFailure.NotConfigured => InstallFailure.NotConfigured,
            DownloadFailure.RevocationNotFresh => InstallFailure.RevocationNotFresh,
            DownloadFailure.NoCandidate => InstallFailure.NoCandidate,
            DownloadFailure.CandidateChanged => InstallFailure.CandidateChanged,
            DownloadFailure.CheckFailed or DownloadFailure.LowStorage or DownloadFailure.Offline or DownloadFailure.RateLimited
                or DownloadFailure.ServerError or DownloadFailure.ClientError or DownloadFailure.InvalidResponse
                or DownloadFailure.SizeMismatch or DownloadFailure.HashMismatch or DownloadFailure.StorageFailed
                or DownloadFailure.NotScheduled => InstallFailure.CheckFailed,
            _ => InstallFailure.CheckFailed,
        };
    }

    /// <summary>Compares the facts of the APK file with the signed manifest (AC-043).</summary>
    /// <param name="facts">The facts that Android read, or null.</param>
    /// <param name="manifest">The manifest.</param>
    /// <returns>None when the APK agrees with the manifest.</returns>
    private static InstallFailure CompareApk(ApkFacts? facts, UpdateManifest manifest)
    {
        return facts switch
        {
            null => InstallFailure.ApkUnreadable,
            _ when !string.Equals(facts.PackageName, manifest.ApplicationId, StringComparison.Ordinal) => InstallFailure.PackageMismatch,
            _ when facts.VersionCode != manifest.VersionCode
                || facts.MinSdk != manifest.MinSdk
                || !string.Equals(facts.VersionName, manifest.Version.ToString(), StringComparison.Ordinal) => InstallFailure.VersionMismatch,
            { SignerSha256: [string signer] } when string.Equals(signer, manifest.SigningCertificateSha256, StringComparison.OrdinalIgnoreCase) => InstallFailure.None,
            _ => InstallFailure.SignerMismatch,
        };
    }

    private async Task<InstallFailure> GuardAsync(InstallPorts ports, DownloadRecord pending, CancellationToken cancellationToken)
    {
        UpdateStatus status = await RunCheckAsync(UpdateCheckTrigger.Manual, cancellationToken).ConfigureAwait(false);
        InstallFailure failure = InstallGate(status, pending.ManifestDigest);
        if (failure != InstallFailure.None)
        {
            return failure;
        }

        UpdateManifest manifest = status.Candidate!.Manifest;
        if (!await _downloader.VerifyPendingAsync(manifest, cancellationToken).ConfigureAwait(false))
        {
            Publish(snapshot => snapshot with { Download = null, Phase = UpdatePhase.Idle });
            return InstallFailure.FileChanged;
        }

        failure = CompareApk(await ports.Inspector.InspectPendingAsync(cancellationToken).ConfigureAwait(false), manifest);
        if (failure != InstallFailure.None)
        {
            // Kynex keeps no APK that it would never install (UPD-001 step 6).
            _ = await _downloader.DiscardAsync(CleanupReason.Rejected, cancellationToken).ConfigureAwait(false);
            Publish(snapshot => snapshot with { Download = null, Phase = UpdatePhase.Idle });
            return failure;
        }

        long free = await _downloader.GetFreeBytesAsync(cancellationToken).ConfigureAwait(false);
        if (free < manifest.ApkSize + ports.MigrationBytes())
        {
            return InstallFailure.LowStorage;
        }

        if (!ports.Installer.CanRequestInstalls)
        {
            return InstallFailure.PermissionNeeded;
        }

        // The user can start a workout while the checks run. The installer must never start during a workout.
        return await ports.Workouts.HasOpenWorkoutAsync(cancellationToken).ConfigureAwait(false) ? InstallFailure.WorkoutOpen : InstallFailure.None;
    }

    private InstallFailure FailInstall(string? tag, InstallFailure failure)
    {
        _listener.OnInstallFailed(tag, failure);
        Publish(snapshot => snapshot with { Install = InstallPhase.Idle, InstallFailure = failure });
        return failure;
    }

    private static UpdatePhase PhaseAtStart(UpdatePhase current, DownloadRecord? kept)
    {
        return current switch
        {
            UpdatePhase.Waiting or UpdatePhase.Downloading => current,
            _ when kept is { IsVerified: true } => UpdatePhase.Ready,
            UpdatePhase.Idle or UpdatePhase.Ready or UpdatePhase.Failed or UpdatePhase.Interrupted => UpdatePhase.Idle,
            _ => UpdatePhase.Idle,
        };
    }

    private static UpdatePhase PhaseAfterCleanup(UpdatePhase current, DownloadRecord? kept)
    {
        return current switch
        {
            UpdatePhase.Waiting or UpdatePhase.Downloading => current,
            _ when kept is { IsVerified: true } => UpdatePhase.Ready,
            UpdatePhase.Ready => UpdatePhase.Idle,
            UpdatePhase.Interrupted when kept is null => UpdatePhase.Idle,
            UpdatePhase.Idle or UpdatePhase.Failed or UpdatePhase.Interrupted => current,
            _ => current,
        };
    }

    private async Task<DownloadResult> TransferAsync(string digest, string? tag, int generation, CancellationToken cancellationToken)
    {
        UpdateStatus status = await RunCheckAsync(UpdateCheckTrigger.Manual, cancellationToken).ConfigureAwait(false);
        DownloadFailure refusal = Gate(status, digest);
        if (refusal != DownloadFailure.None)
        {
            await RefuseAsync(tag, refusal, cancellationToken).ConfigureAwait(false);
            return new DownloadResult(DownloadOutcome.Failed, refusal, 0);
        }

        PublishIfCurrent(generation, snapshot => snapshot with { Phase = UpdatePhase.Downloading, Progress = null });
        DownloadResult result = await _downloader.DownloadAsync(status.Candidate!, new Reporter(this, generation), cancellationToken).ConfigureAwait(false);
        if (result.Outcome != DownloadOutcome.Interrupted)
        {
            await ChangePreferencesAsync(current => current with { ConsentedDigest = null, ConsentedTag = null }, CancellationToken.None).ConfigureAwait(false);
        }

        InstalledRelease device = await _installed(CancellationToken.None).ConfigureAwait(false);
        DownloadRecord? kept = await CleanUpAsync(status, device, CancellationToken.None).ConfigureAwait(false);
        UpdatePhase phase = result.Outcome switch
        {
            DownloadOutcome.Ready => UpdatePhase.Ready,
            DownloadOutcome.Interrupted => UpdatePhase.Interrupted,
            DownloadOutcome.Failed => UpdatePhase.Failed,
            _ => UpdatePhase.Failed,
        };
        PublishIfCurrent(generation, snapshot => snapshot with { Phase = phase, Failure = result.Failure, Download = kept });
        return result;
    }

    private async Task<UpdateStatus> RunCheckAsync(UpdateCheckTrigger trigger, CancellationToken cancellationToken)
    {
        Publish(snapshot => snapshot with { IsChecking = true });
        try
        {
            InstalledRelease device = await _installed(cancellationToken).ConfigureAwait(false);
            UpdateStatus status = await _checker.CheckAsync(trigger, device, cancellationToken).ConfigureAwait(false);
            (bool ran, DownloadRecord? kept) = await TryCleanUpAsync(status, device, cancellationToken).ConfigureAwait(false);
            Publish(snapshot => ran
                ? snapshot with { Status = status, Download = kept, Phase = PhaseAfterCleanup(snapshot.Phase, kept) }
                : snapshot with { Status = status });
            return status;
        }
        finally
        {
            Publish(snapshot => snapshot with { IsChecking = false });
        }
    }

    private async Task RefuseAsync(string? tag, DownloadFailure reason, CancellationToken cancellationToken)
    {
        _listener.OnRefused(tag, reason);
        await ChangePreferencesAsync(current => current with { ConsentedDigest = null, ConsentedTag = null }, cancellationToken).ConfigureAwait(false);
        Publish(snapshot => snapshot with { Phase = UpdatePhase.Failed, Failure = reason, Progress = null });
    }

    private async Task NotifyAsync(CancellationToken cancellationToken)
    {
        UpdateSnapshot snapshot = Snapshot;
        if (!snapshot.IsBannerVisible || !snapshot.Preferences.NotificationsEnabled)
        {
            return;
        }

        string version = snapshot.Candidate!.Manifest.Version.ToString();
        if (string.Equals(snapshot.Preferences.NotifiedVersion, version, StringComparison.Ordinal))
        {
            return;
        }

        _notifier.ShowAvailable(snapshot.Candidate);
        await ChangePreferencesAsync(current => current with { NotifiedVersion = version }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<DownloadRecord?> CleanUpAsync(UpdateStatus? status, InstalledRelease device, CancellationToken cancellationToken)
    {
        try
        {
            return await _downloader.CleanUpAsync(status, device, cancellationToken).ConfigureAwait(false);
        }
        catch (UpdateDownloadStoreException)
        {
            return Snapshot.Download;
        }
    }

    private async Task RecoverAsync(CancellationToken cancellationToken)
    {
        UpdateSnapshot snapshot = Snapshot;
        string? tag = snapshot.Preferences.ConsentedTag;
        if (snapshot.Preferences.ConsentedDigest is null || snapshot.Download is { IsVerified: true } || Volatile.Read(ref _transfer) is not null)
        {
            return;
        }

        if (_scheduler.IsPending)
        {
            _listener.OnRecovered(tag, TransferRecovery.JobPending);
            Publish(current => current with { Phase = UpdatePhase.Waiting, Failure = DownloadFailure.None });
            return;
        }

        if (_scheduler.StoppedByUser)
        {
            // The consent goes, so that no later start resumes the download without a tap. The partial file stays, and a
            // tap on Download resumes it.
            _listener.OnRecovered(tag, TransferRecovery.StoppedByUser);
            await ChangePreferencesAsync(current => current with { ConsentedDigest = null, ConsentedTag = null }, cancellationToken).ConfigureAwait(false);
            Publish(current => current with { Phase = UpdatePhase.Interrupted, Failure = DownloadFailure.None });
            return;
        }

        DownloadRecord? record = snapshot.Download;
        long remaining = record is null ? 0 : record.ApkSize - record.PartialBytes;
        bool scheduled = _scheduler.Schedule(remaining);
        _listener.OnRecovered(tag, scheduled ? TransferRecovery.Rescheduled : TransferRecovery.NotRescheduled);
        Publish(current => current with { Phase = scheduled ? UpdatePhase.Waiting : UpdatePhase.Interrupted, Failure = DownloadFailure.None });
    }

    /// <summary>
    /// Runs the cleanup when no run holds the storage. When it removes the download because the partial file expired, the
    /// release is installed, revoked or no longer offered, the consent for that release goes too, and a job that waits is
    /// cancelled: a new download needs a new tap. The consent for another release stays, and so does the consent of a
    /// running transfer. Kynex shows no failure for this.
    /// </summary>
    /// <param name="status">The last update status, or null.</param>
    /// <param name="device">The installed app.</param>
    /// <param name="cancellationToken">Cancels the cleanup.</param>
    /// <returns>Ran is false when a run holds the storage. Kept is the record that stays, or null.</returns>
    private async Task<(bool Ran, DownloadRecord? Kept)> TryCleanUpAsync(UpdateStatus? status, InstalledRelease device, CancellationToken cancellationToken)
    {
        bool ran;
        DownloadRecord? kept;
        CleanupReason? removed;
        string? removedTag;
        try
        {
            (ran, kept, removed, removedTag) = await _downloader.TryCleanUpAsync(status, device, cancellationToken).ConfigureAwait(false);
        }
        catch (UpdateDownloadStoreException)
        {
            return (false, null);
        }

        // The check inside a transfer keeps the consent and the job: the consent can be a new tap for the removed release,
        // and the gate of the transfer refuses a release that Kynex must not download.
        bool consented = removedTag is not null && string.Equals(Snapshot.Preferences.ConsentedTag, removedTag, StringComparison.Ordinal);
        bool idle = Volatile.Read(ref _transfer) is null;
        if (consented && idle && removed is CleanupReason.Expired or CleanupReason.Installed or CleanupReason.Revoked or CleanupReason.Obsolete)
        {
            _scheduler.Cancel();
            await ChangePreferencesAsync(current => current with { ConsentedDigest = null, ConsentedTag = null }, cancellationToken).ConfigureAwait(false);
            Publish(snapshot => snapshot.Phase is UpdatePhase.Interrupted or UpdatePhase.Waiting ? snapshot with { Phase = UpdatePhase.Idle, Progress = null } : snapshot);
        }

        return (ran, kept);
    }

    private async Task<UpdatePreferences> EnsurePreferencesAsync(CancellationToken cancellationToken)
    {
        await _preferencesGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await LoadOnceAsync(cancellationToken).ConfigureAwait(false);
            return Snapshot.Preferences;
        }
        finally
        {
            _ = _preferencesGate.Release();
        }
    }

    private async Task ChangePreferencesAsync(Func<UpdatePreferences, UpdatePreferences> change, CancellationToken cancellationToken)
    {
        await _preferencesGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await LoadOnceAsync(cancellationToken).ConfigureAwait(false);
            UpdatePreferences changed = change(Snapshot.Preferences);
            Publish(snapshot => snapshot with { Preferences = changed });
            await _preferences.SaveAsync(changed, cancellationToken).ConfigureAwait(false);
        }
        catch (UpdateStateException)
        {
            // The choice stays for this process. The next save tries again.
        }
        finally
        {
            _ = _preferencesGate.Release();
        }
    }

    /// <summary>Reads the stored preferences the first time. The caller holds the preference gate.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    private async Task LoadOnceAsync(CancellationToken cancellationToken)
    {
        if (_preferencesLoaded)
        {
            return;
        }

        try
        {
            UpdatePreferences stored = await _preferences.LoadAsync(cancellationToken).ConfigureAwait(false);
            Publish(snapshot => snapshot with { Preferences = stored });
        }
        catch (UpdateStateException)
        {
            // The defaults stay for this process.
        }

        _preferencesLoaded = true;
    }

    private async Task CancelTransferAsync()
    {
        CancellationTokenSource? transfer = Volatile.Read(ref _transfer);
        if (transfer is null)
        {
            return;
        }

        try
        {
            await transfer.CancelAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // The transfer ended.
        }
    }

    private void PublishIfCurrent(int generation, Func<UpdateSnapshot, UpdateSnapshot> change)
    {
        if (Volatile.Read(ref _generation) == generation)
        {
            Publish(change);
        }
    }

    private void Publish(Func<UpdateSnapshot, UpdateSnapshot> change)
    {
        lock (_lock)
        {
            _snapshot = change(_snapshot);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Reporter(UpdateCenter center, int generation) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value)
        {
            center.PublishIfCurrent(generation, snapshot => snapshot with { Progress = value });
        }
    }
}
