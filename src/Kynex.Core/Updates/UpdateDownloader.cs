using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>
/// Downloads the APK of one update candidate into the app-private download store (R-046, UPD-001 steps 5 and 6). It
/// resumes a partial file only with a strong entity tag and a valid partial response, else it starts again from byte 0
/// (UPD-F02). It retries a transient failure with exponential backoff and jitter, at most <see cref="MaxAttempts"/>
/// times (UPD-F01). It checks the free space before each attempt and never writes past the size of the signed manifest
/// (AC-054). It marks the file ready only when its size and SHA-256 match the signed manifest (UPD-F03). It keeps at most
/// one download: a download of another release removes the old files first. The caller decides that the user asked for
/// the download and that the revocation ledger is fresh. A ready APK still needs the checks of the installer (invariant
/// 13). Only one run or removal works at a time.
/// </summary>
/// <param name="source">The APK source.</param>
/// <param name="store">The download store.</param>
/// <param name="time">The clock.</param>
/// <param name="listener">The receiver of the diagnostic events.</param>
/// <param name="jitter">A source of numbers from 0 to 1 for the backoff jitter, or null for a random source.</param>
/// <param name="delay">Waits before a retry, or null to wait on the clock.</param>
public sealed class UpdateDownloader(
    IApkSource source,
    IUpdateDownloadStore store,
    TimeProvider time,
    IUpdateDownloadListener listener,
    Func<double>? jitter = null,
    Func<TimeSpan, CancellationToken, Task>? delay = null) : IDisposable
{
    private const int JITTER_STEPS = 1000;

    private readonly IUpdateDownloadStore _store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private readonly IUpdateDownloadListener _listener = listener ?? throw new ArgumentNullException(nameof(listener));
    private readonly ApkTransferPolicy _policy = new(
        source ?? throw new ArgumentNullException(nameof(source)),
        jitter ?? (() => RandomNumberGenerator.GetInt32(JITTER_STEPS) / (double)JITTER_STEPS),
        delay ?? ((wait, cancellationToken) => Task.Delay(wait, time, cancellationToken)));

    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Gets the most attempts of one run.</summary>
    public static int MaxAttempts => 5;

    /// <summary>Gets the delay before the first retry. Each next retry waits twice as long.</summary>
    public static TimeSpan FirstDelay => TimeSpan.FromSeconds(2);

    /// <summary>Gets the longest delay between two attempts.</summary>
    public static TimeSpan MaxDelay => TimeSpan.FromMinutes(1);

    /// <summary>Gets the longest "Retry-After" that Kynex waits for. A longer one stops the run.</summary>
    public static TimeSpan MaxRetryAfter => TimeSpan.FromMinutes(15);

    /// <summary>Gets the free space that must stay after the rest of the APK, in bytes.</summary>
    public static long ReserveBytes => 64L * 1024 * 1024;

    /// <summary>Gets how long a partial download stays after its start (UPD-001 step 6). The default is 7 days.</summary>
    public static TimeSpan PartialTimeToLive => TimeSpan.FromDays(7);

    /// <summary>
    /// Downloads the APK of a candidate, or resumes its partial file. A stop of the token keeps the partial file and
    /// returns <see cref="DownloadOutcome.Interrupted"/>.
    /// </summary>
    /// <param name="candidate">The candidate that the user chose, with its verified manifest.</param>
    /// <param name="progress">Receives the measured progress, or null.</param>
    /// <param name="cancellationToken">Stops the run and keeps the partial file.</param>
    /// <returns>The result.</returns>
    public async Task<DownloadResult> DownloadAsync(UpdateCandidate candidate, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        string tag = candidate.Manifest.Tag;
        DownloadResult result;
        try
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            result = new DownloadResult(DownloadOutcome.Interrupted, DownloadFailure.None, 0);
            _listener.OnFinished(tag, result);
            return result;
        }

        try
        {
            result = await RunAsync(candidate, progress, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ = _gate.Release();
        }

        _listener.OnFinished(tag, result);
        return result;
    }

    /// <summary>Removes the record and each download file, for example after a cancel by the user.</summary>
    /// <param name="reason">Why.</param>
    /// <param name="cancellationToken">Cancels the wait for a run that works.</param>
    /// <returns>True when files were there.</returns>
    /// <exception cref="UpdateDownloadStoreException">The store could not remove the files.</exception>
    public async Task<bool> DiscardAsync(CleanupReason reason, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DownloadRecord? record = await _store.ReadRecordAsync(cancellationToken).ConfigureAwait(false);
            if (record is null && !await _store.HasFilesAsync(cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            await RemoveAsync(record?.Tag, reason, cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>
    /// Removes the download files that Kynex must not keep (UPD-001 step 6, R-053): files with no record, a record with
    /// no file, a version that the installed version code reaches, a version or APK hash that a ledger in any state
    /// revokes, a download that a fresh check no longer offers, and a partial download older than
    /// <see cref="PartialTimeToLive"/>. A check that is not fresh never makes a download obsolete.
    /// </summary>
    /// <param name="status">The last update status, or null when there is none.</param>
    /// <param name="installed">The installed app.</param>
    /// <param name="cancellationToken">Cancels the wait for a run that works.</param>
    /// <returns>The record that stays, or null.</returns>
    /// <exception cref="UpdateDownloadStoreException">The store failed.</exception>
    public async Task<DownloadRecord?> CleanUpAsync(UpdateStatus? status, InstalledRelease installed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installed);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return (await CleanUpHeldAsync(status, installed, cancellationToken).ConfigureAwait(false)).Kept;
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>
    /// Runs the cleanup of <see cref="CleanUpAsync"/> only when no download run works on the storage. A check or an app
    /// start never waits for a transfer: the transfer runs the cleanup at its end.
    /// </summary>
    /// <param name="status">The last update status, or null when there is none.</param>
    /// <param name="installed">The installed app.</param>
    /// <param name="cancellationToken">Cancels the cleanup.</param>
    /// <returns>
    /// Ran is false when a run works on the storage. Kept is the record that stays, or null. Removed is the reason when
    /// the cleanup removed files, or null. RemovedTag is the release tag of the removed record, or null.
    /// </returns>
    /// <exception cref="UpdateDownloadStoreException">The store failed.</exception>
    public async Task<(bool Ran, DownloadRecord? Kept, CleanupReason? Removed, string? RemovedTag)> TryCleanUpAsync(UpdateStatus? status, InstalledRelease installed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installed);
        if (!await _gate.WaitAsync(TimeSpan.Zero, cancellationToken).ConfigureAwait(false))
        {
            return (false, null, null, null);
        }

        try
        {
            (DownloadRecord? kept, CleanupReason? removed, string? removedTag) = await CleanUpHeldAsync(status, installed, cancellationToken).ConfigureAwait(false);
            return (true, kept, removed, removedTag);
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>Gets the free space of the download storage.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The free bytes.</returns>
    /// <exception cref="UpdateDownloadStoreException">The store failed.</exception>
    public Task<long> GetFreeBytesAsync(CancellationToken cancellationToken)
    {
        return _store.GetFreeBytesAsync(cancellationToken);
    }

    /// <summary>
    /// Checks the pending APK again before the installation: the record is verified and for the manifest, and the file has
    /// the size and the SHA-256 of the manifest. Kynex removes a file that changed (UPD-F03).
    /// </summary>
    /// <param name="manifest">The manifest of the release that a fresh check offers.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>True when the pending file is the APK of the manifest.</returns>
    /// <exception cref="UpdateDownloadStoreException">The store failed.</exception>
    public async Task<bool> VerifyPendingAsync(UpdateManifest manifest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DownloadRecord? record = await _store.ReadRecordAsync(cancellationToken).ConfigureAwait(false);
            if (record is not { IsVerified: true } || !record.IsFor(manifest))
            {
                return false;
            }

            bool same = await _store.GetVerifiedLengthAsync(cancellationToken).ConfigureAwait(false) == manifest.ApkSize
                && string.Equals(await HashVerifiedAsync(cancellationToken).ConfigureAwait(false), manifest.ApkSha256, StringComparison.Ordinal);
            if (!same)
            {
                await RemoveAsync(record.Tag, CleanupReason.Altered, cancellationToken).ConfigureAwait(false);
            }

            return same;
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _gate.Dispose();
    }

    private async Task<DownloadResult> RunAsync(UpdateCandidate candidate, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        long bytes = 0;
        try
        {
            DownloadRecord record = await PrepareAsync(candidate.Manifest, cancellationToken).ConfigureAwait(false);
            bytes = record.PartialBytes;
            if (record.IsVerified)
            {
                return new DownloadResult(DownloadOutcome.Ready, DownloadFailure.None, record.ApkSize);
            }

            ApkTransfer transfer = new(_policy, _store, _listener, candidate.Apk, record, progress);
            DownloadResult result = await transfer.RunAsync(cancellationToken).ConfigureAwait(false);
            if (result.Outcome == DownloadOutcome.Failed && IsPermanent(result.Failure))
            {
                await RemoveAsync(record.Tag, CleanupReason.Failed, cancellationToken).ConfigureAwait(false);
            }

            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            long kept = await KeptBytesAsync().ConfigureAwait(false);
            return new DownloadResult(DownloadOutcome.Interrupted, DownloadFailure.None, kept);
        }
        catch (UpdateDownloadStoreException)
        {
            await TryRemoveAsync(candidate.Manifest.Tag).ConfigureAwait(false);
            return new DownloadResult(DownloadOutcome.Failed, DownloadFailure.StorageFailed, bytes);
        }
    }

    private async Task<DownloadRecord> PrepareAsync(UpdateManifest manifest, CancellationToken cancellationToken)
    {
        DownloadRecord? record = await _store.ReadRecordAsync(cancellationToken).ConfigureAwait(false);
        DateTimeOffset now = _time.GetUtcNow();
        CleanupReason? cleanup = await CheckRecordAsync(record, manifest, now, cancellationToken).ConfigureAwait(false);
        if (cleanup is null && record is not null)
        {
            return record.IsVerified ? record : await TrimAsync(record, cancellationToken).ConfigureAwait(false);
        }

        if (cleanup is { } reason)
        {
            await RemoveAsync(record?.Tag, reason, cancellationToken).ConfigureAwait(false);
        }

        DownloadRecord started = DownloadRecord.Start(manifest, now);
        await _store.SaveRecordAsync(started, cancellationToken).ConfigureAwait(false);
        await _store.SetPartialLengthAsync(0, cancellationToken).ConfigureAwait(false);
        return started;
    }

    private async Task<CleanupReason?> CheckRecordAsync(DownloadRecord? record, UpdateManifest manifest, DateTimeOffset now, CancellationToken cancellationToken)
    {
        bool hasFiles = record is null && await _store.HasFilesAsync(cancellationToken).ConfigureAwait(false);
        long? verifiedLength = record is { IsVerified: true } ? await _store.GetVerifiedLengthAsync(cancellationToken).ConfigureAwait(false) : null;
        return record switch
        {
            null => hasFiles ? CleanupReason.Orphan : null,
            _ when !record.IsFor(manifest) => CleanupReason.Obsolete,
            { IsVerified: true } => verifiedLength == record.ApkSize ? null : CleanupReason.Orphan,
            _ => now - record.StartedAt > PartialTimeToLive ? CleanupReason.Expired : null,
        };
    }

    private async Task<(DownloadRecord? Kept, CleanupReason? Removed, string? RemovedTag)> CleanUpHeldAsync(UpdateStatus? status, InstalledRelease installed, CancellationToken cancellationToken)
    {
        DownloadRecord? record = await _store.ReadRecordAsync(cancellationToken).ConfigureAwait(false);
        CleanupReason? reason = record is null
            ? await OrphanFilesAsync(cancellationToken).ConfigureAwait(false)
            : await StaleReasonAsync(record, status, installed, cancellationToken).ConfigureAwait(false);
        if (reason is null)
        {
            return (record, null, null);
        }

        await RemoveAsync(record?.Tag, reason.Value, cancellationToken).ConfigureAwait(false);
        return (null, reason, record?.Tag);
    }

    private async Task<DownloadRecord> TrimAsync(DownloadRecord record, CancellationToken cancellationToken)
    {
        long length = await _store.GetPartialLengthAsync(cancellationToken).ConfigureAwait(false);
        long confirmed = Math.Clamp(Math.Min(record.PartialBytes, length), 0, record.ApkSize);
        await _store.SetPartialLengthAsync(confirmed, cancellationToken).ConfigureAwait(false);
        if (confirmed == record.PartialBytes)
        {
            return record;
        }

        DownloadRecord trimmed = record with { PartialBytes = confirmed };
        await _store.SaveRecordAsync(trimmed, cancellationToken).ConfigureAwait(false);
        return trimmed;
    }

    private async Task RemoveAsync(string? tag, CleanupReason reason, CancellationToken cancellationToken)
    {
        await _store.DeleteAllAsync(cancellationToken).ConfigureAwait(false);
        _listener.OnCleanedUp(tag, reason);
    }

    private async Task TryRemoveAsync(string tag)
    {
        try
        {
            await RemoveAsync(tag, CleanupReason.Failed, CancellationToken.None).ConfigureAwait(false);
        }
        catch (UpdateDownloadStoreException)
        {
            // The next cleanup tries again. The record has no confirmed bytes beyond the file.
        }
    }

    private async Task<long> KeptBytesAsync()
    {
        try
        {
            DownloadRecord? record = await _store.ReadRecordAsync(CancellationToken.None).ConfigureAwait(false);
            return record?.PartialBytes ?? 0;
        }
        catch (UpdateDownloadStoreException)
        {
            return 0;
        }
    }

    private async Task<CleanupReason?> OrphanFilesAsync(CancellationToken cancellationToken)
    {
        return await _store.HasFilesAsync(cancellationToken).ConfigureAwait(false) ? CleanupReason.Orphan : null;
    }

    private async Task<CleanupReason?> StaleReasonAsync(DownloadRecord record, UpdateStatus? status, InstalledRelease installed, CancellationToken cancellationToken)
    {
        bool hasFile = record.IsVerified
            ? await _store.GetVerifiedLengthAsync(cancellationToken).ConfigureAwait(false) == record.ApkSize
            : await _store.GetPartialLengthAsync(cancellationToken).ConfigureAwait(false) > 0;
        bool fresh = status is { Outcome: UpdateCheckOutcome.Completed, Revocation: RevocationState.Fresh, IsCached: false };
        bool offered = string.Equals(status?.Candidate?.Manifest.Digest, record.ManifestDigest, StringComparison.Ordinal);
        return record switch
        {
            _ when !hasFile => CleanupReason.Orphan,
            _ when record.VersionCode <= installed.VersionCode => CleanupReason.Installed,
            _ when status?.Ledger?.IsRevoked(record.Version, record.ApkSha256) == true => CleanupReason.Revoked,
            _ when fresh && !offered => CleanupReason.Obsolete,
            { IsVerified: false } when _time.GetUtcNow() - record.StartedAt > PartialTimeToLive => CleanupReason.Expired,
            _ => null,
        };
    }

    private async Task<string> HashVerifiedAsync(CancellationToken cancellationToken)
    {
        try
        {
            Stream file = await _store.OpenVerifiedForReadAsync(cancellationToken).ConfigureAwait(false);
            await using (file.ConfigureAwait(false))
            {
                byte[] hash = await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false);
                return Convert.ToHexStringLower(hash);
            }
        }
        catch (IOException exception)
        {
            throw new UpdateDownloadStoreException("The verified file cannot be read.", exception);
        }
    }

    private static bool IsPermanent(DownloadFailure failure)
    {
        return failure is DownloadFailure.ClientError or DownloadFailure.InvalidResponse or DownloadFailure.SizeMismatch
            or DownloadFailure.HashMismatch or DownloadFailure.StorageFailed;
    }
}
