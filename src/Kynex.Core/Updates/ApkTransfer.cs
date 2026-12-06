using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>
/// One download run of <see cref="UpdateDownloader"/>: the attempts, the restarts, the copy of the body to the partial
/// file and the check of the finished file. The record holds the bytes that are flushed to disk.
/// </summary>
/// <param name="policy">The source and the retry timing.</param>
/// <param name="store">The download store.</param>
/// <param name="listener">The receiver of the diagnostic events.</param>
/// <param name="apk">The APK asset.</param>
/// <param name="record">The record to continue.</param>
/// <param name="progress">Receives the measured progress, or null.</param>
internal sealed class ApkTransfer(
    ApkTransferPolicy policy,
    IUpdateDownloadStore store,
    IUpdateDownloadListener listener,
    ReleaseAsset apk,
    DownloadRecord record,
    IProgress<DownloadProgress>? progress)
{
    private const int BUFFER_BYTES = 64 * 1024;
    private const long CHECKPOINT_BYTES = 1024 * 1024;
    private const int MAX_RESTARTS = 2;

    private DownloadRecord _record = record;
    private int _restarts;

    /// <summary>Runs the attempts until the file is ready, a failure stops the run or the token stops it.</summary>
    /// <param name="cancellationToken">Stops the run. The partial file and its record stay.</param>
    /// <returns>The result.</returns>
    /// <exception cref="UpdateDownloadStoreException">The store failed.</exception>
    public async Task<DownloadResult> RunAsync(CancellationToken cancellationToken)
    {
        progress?.Report(new DownloadProgress(_record.PartialBytes, _record.ApkSize));
        int attempt = 1;
        while (true)
        {
            Step step = await AttemptAsync(cancellationToken).ConfigureAwait(false);
            if (step.Result is { } result)
            {
                return result;
            }

            if (step.Restart is { } reason)
            {
                if (!await RestartAsync(reason, cancellationToken).ConfigureAwait(false))
                {
                    return Failed(DownloadFailure.InvalidResponse);
                }

                continue;
            }

            if (await WaitAsync(attempt, step.Category, step.RetryAfter, cancellationToken).ConfigureAwait(false) is { } stop)
            {
                return stop;
            }

            attempt++;
        }
    }

    private static DownloadFailure Map(RetryCategory category)
    {
        return category switch
        {
            RetryCategory.Offline => DownloadFailure.Offline,
            RetryCategory.RateLimited => DownloadFailure.RateLimited,
            RetryCategory.ServerError => DownloadFailure.ServerError,
            RetryCategory.ClientError => DownloadFailure.ClientError,
            RetryCategory.None or RetryCategory.InvalidResponse => DownloadFailure.InvalidResponse,
            _ => DownloadFailure.InvalidResponse,
        };
    }

    private async Task<Step> AttemptAsync(CancellationToken cancellationToken)
    {
        long remaining = _record.ApkSize - _record.PartialBytes;
        if (await store.GetFreeBytesAsync(cancellationToken).ConfigureAwait(false) < remaining + UpdateDownloader.ReserveBytes)
        {
            return Step.Done(Failed(DownloadFailure.LowStorage));
        }

        if (_record.PartialBytes > 0 && _record.EntityTag is null)
        {
            return Step.Restarted(DownloadRestart.NoValidator);
        }

        ApkRange? range = _record.PartialBytes > 0 ? new ApkRange(_record.PartialBytes, _record.EntityTag!) : null;
        ApkResponse response = await policy.Source.OpenAsync(apk, range, cancellationToken).ConfigureAwait(false);
        await using (response.ConfigureAwait(false))
        {
            return response.Status switch
            {
                ApkResponseStatus.Full => await ReadFullAsync(response, range, cancellationToken).ConfigureAwait(false),
                ApkResponseStatus.Partial => await ReadPartialAsync(response, range, cancellationToken).ConfigureAwait(false),
                ApkResponseStatus.RangeNotSatisfiable when range is not null => Step.Restarted(DownloadRestart.RangeRefused),
                ApkResponseStatus.Failed => Step.Retry(response.Failure, response.RetryAfter),
                _ => Step.Retry(RetryCategory.InvalidResponse, retryAfter: null),
            };
        }
    }

    private async Task<Step> ReadFullAsync(ApkResponse response, ApkRange? range, CancellationToken cancellationToken)
    {
        if (range is not null && !await RestartAsync(DownloadRestart.RangeIgnored, cancellationToken).ConfigureAwait(false))
        {
            return Step.Done(Failed(DownloadFailure.InvalidResponse));
        }

        if (response.Headers.Length is { } length && length != _record.ApkSize)
        {
            return Step.Done(Failed(DownloadFailure.SizeMismatch));
        }

        _record = _record with { EntityTag = response.Headers.HasStrongEntityTag ? response.Headers.EntityTag : null };
        await store.SaveRecordAsync(_record, cancellationToken).ConfigureAwait(false);
        return await CopyAsync(response.Body!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Step> ReadPartialAsync(ApkResponse response, ApkRange? range, CancellationToken cancellationToken)
    {
        ApkHeaders headers = response.Headers;
        bool sameValidator = range is not null && headers.HasStrongEntityTag && string.Equals(headers.EntityTag, range.EntityTag, StringComparison.Ordinal);
        bool continues = range is not null && headers.RangeStart == range.Offset && headers.RangeEnd == _record.ApkSize - 1 && headers.RangeTotal == _record.ApkSize;
        return (range, sameValidator, continues) switch
        {
            (null, _, _) => Step.Retry(RetryCategory.InvalidResponse, retryAfter: null),
            (_, false, _) => Step.Restarted(DownloadRestart.ValidatorChanged),
            (_, true, false) => Step.Restarted(DownloadRestart.WrongRange),
            _ => await CopyAsync(response.Body!, cancellationToken).ConfigureAwait(false),
        };
    }

    private async Task<Step> CopyAsync(Stream body, CancellationToken cancellationToken)
    {
        Step? stop;
        Stream file = await store.OpenPartialForAppendAsync(cancellationToken).ConfigureAwait(false);
        await using (file.ConfigureAwait(false))
        {
            stop = await AppendAsync(body, file, cancellationToken).ConfigureAwait(false);
        }

        return stop ?? (_record.PartialBytes < _record.ApkSize
            ? Step.Retry(RetryCategory.Offline, retryAfter: null)
            : Step.Done(await VerifyAsync(cancellationToken).ConfigureAwait(false)));
    }

    private async Task<Step?> AppendAsync(Stream body, Stream file, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[BUFFER_BYTES];
        long written = _record.PartialBytes;
        long checkpoint = written;
        while (true)
        {
            int read;
            try
            {
                read = await body.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            }
            catch (IOException)
            {
                await CheckpointAsync(file, written, cancellationToken).ConfigureAwait(false);
                return Step.Retry(RetryCategory.Offline, retryAfter: null);
            }
            catch (OperationCanceledException)
            {
                await CheckpointAsync(file, written, CancellationToken.None).ConfigureAwait(false);
                throw;
            }

            if (read == 0)
            {
                await CheckpointAsync(file, written, cancellationToken).ConfigureAwait(false);
                return null;
            }

            if (written + read > _record.ApkSize)
            {
                return Step.Done(Failed(DownloadFailure.SizeMismatch));
            }

            await WriteAsync(file, buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            written += read;
            if (written - checkpoint >= CHECKPOINT_BYTES)
            {
                await CheckpointAsync(file, written, cancellationToken).ConfigureAwait(false);
                checkpoint = written;
            }
        }
    }

    private static async Task WriteAsync(Stream file, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        try
        {
            await file.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            throw new UpdateDownloadStoreException("The partial file cannot be written.", exception);
        }
    }

    private async Task CheckpointAsync(Stream file, long written, CancellationToken cancellationToken)
    {
        if (written == _record.PartialBytes)
        {
            return;
        }

        try
        {
            await file.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            throw new UpdateDownloadStoreException("The partial file cannot be flushed.", exception);
        }

        _record = _record with { PartialBytes = written };
        await store.SaveRecordAsync(_record, cancellationToken).ConfigureAwait(false);
        progress?.Report(new DownloadProgress(written, _record.ApkSize));
    }

    private async Task<DownloadResult> VerifyAsync(CancellationToken cancellationToken)
    {
        string sha256 = await HashAsync(cancellationToken).ConfigureAwait(false);
        if (!string.Equals(sha256, _record.ApkSha256, StringComparison.Ordinal))
        {
            return Failed(DownloadFailure.HashMismatch);
        }

        await store.PromoteAsync(cancellationToken).ConfigureAwait(false);
        _record = _record with { IsVerified = true, PartialBytes = _record.ApkSize };
        await store.SaveRecordAsync(_record, cancellationToken).ConfigureAwait(false);
        return new DownloadResult(DownloadOutcome.Ready, DownloadFailure.None, _record.ApkSize);
    }

    private async Task<string> HashAsync(CancellationToken cancellationToken)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[BUFFER_BYTES];
        try
        {
            Stream file = await store.OpenPartialForReadAsync(cancellationToken).ConfigureAwait(false);
            await using (file.ConfigureAwait(false))
            {
                int read;
                while ((read = await file.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                }
            }
        }
        catch (IOException exception)
        {
            throw new UpdateDownloadStoreException("The partial file cannot be read.", exception);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private async Task<bool> RestartAsync(DownloadRestart reason, CancellationToken cancellationToken)
    {
        _restarts++;
        if (_restarts > MAX_RESTARTS)
        {
            return false;
        }

        listener.OnRestart(_record.Tag, reason);
        _record = _record with { PartialBytes = 0, EntityTag = null };
        await store.SetPartialLengthAsync(0, cancellationToken).ConfigureAwait(false);
        await store.SaveRecordAsync(_record, cancellationToken).ConfigureAwait(false);
        progress?.Report(new DownloadProgress(0, _record.ApkSize));
        return true;
    }

    private async Task<DownloadResult?> WaitAsync(int attempt, RetryCategory category, TimeSpan? retryAfter, CancellationToken cancellationToken)
    {
        bool transient = category is RetryCategory.Offline or RetryCategory.ServerError or RetryCategory.RateLimited;
        if (!transient || attempt >= UpdateDownloader.MaxAttempts || retryAfter > UpdateDownloader.MaxRetryAfter)
        {
            return Failed(Map(category));
        }

        TimeSpan delay = policy.Backoff(attempt, retryAfter);
        listener.OnRetry(new DownloadRetry(_record.Tag, attempt, category, delay));
        await policy.Delay(delay, cancellationToken).ConfigureAwait(false);
        return null;
    }

    private DownloadResult Failed(DownloadFailure failure)
    {
        return new DownloadResult(DownloadOutcome.Failed, failure, _record.PartialBytes);
    }

    private sealed record Step(DownloadResult? Result, DownloadRestart? Restart, RetryCategory Category, TimeSpan? RetryAfter)
    {
        public static Step Done(DownloadResult result)
        {
            return new Step(result, Restart: null, RetryCategory.None, RetryAfter: null);
        }

        public static Step Restarted(DownloadRestart reason)
        {
            return new Step(Result: null, reason, RetryCategory.None, RetryAfter: null);
        }

        public static Step Retry(RetryCategory category, TimeSpan? retryAfter)
        {
            return new Step(Result: null, Restart: null, category, retryAfter);
        }
    }
}
