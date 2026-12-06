using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// Streams the APK asset of a release from GitHub (UPD-001 step 5). It requests only an asset of the pinned repository,
/// sends no credentials and no cookie, and follows a redirect only to an allowed GitHub host over HTTPS. A resume sends
/// "Range" and "If-Range" with the strong entity tag on each hop. A body that sends no byte for the stall timeout fails
/// with an <see cref="IOException"/>.
/// </summary>
public sealed class GitHubApkSource : IApkSource, IDisposable
{
    private const string ASSET_ACCEPT = "application/octet-stream";

    private readonly GitHubHttp _http;
    private readonly TimeProvider _time;
    private readonly TimeSpan _stallTimeout;
    private readonly string _downloadsPath;

    /// <summary>Initializes a source.</summary>
    /// <param name="handler">The HTTP handler. It must not follow redirects or decompress. The caller keeps the ownership.</param>
    /// <param name="trust">The pinned trust anchor with the repository.</param>
    /// <param name="time">The clock, for the timeouts and the reset of a rate limit.</param>
    /// <param name="stallTimeout">How long a body can send no byte, or null for <see cref="StallTimeout"/>.</param>
    public GitHubApkSource(HttpMessageHandler handler, UpdateTrust trust, TimeProvider time, TimeSpan? stallTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(trust);
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _http = new GitHubHttp(handler, time);
        _stallTimeout = stallTimeout ?? StallTimeout;
        _downloadsPath = "/" + trust.RepositoryOwner + "/" + trust.RepositoryName + "/releases/download/";
    }

    /// <summary>Gets how long a body can send no byte before the request fails.</summary>
    public static TimeSpan StallTimeout { get; } = TimeSpan.FromSeconds(30);

    /// <summary>Creates the HTTP handler for the source. It follows no redirect, keeps no cookie and does not decompress, so that a range is a byte range of the file.</summary>
    /// <returns>The handler. The caller owns it.</returns>
    public static HttpMessageHandler CreateHandler()
    {
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
    }

    /// <inheritdoc/>
    public async Task<ApkResponse> OpenAsync(ReleaseAsset apk, ApkRange? range, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(apk);
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsRepositoryAsset(apk.DownloadUri))
        {
            return ApkResponse.Failed(RetryCategory.InvalidResponse);
        }

        GitHubStream result = await _http.OpenAsync(apk.DownloadUri, ASSET_ACCEPT, headers => AddRange(headers, range), cancellationToken).ConfigureAwait(false);
        if (result.Response is not { } response)
        {
            return ApkResponse.Failed(result.Failure);
        }

        try
        {
            return await ReadAsync(response, result.RetryAfter, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _http.Dispose();
    }

    private static void AddRange(HttpRequestHeaders headers, ApkRange? range)
    {
        if (range is null)
        {
            return;
        }

        headers.Range = new RangeHeaderValue(range.Offset, to: null);
        _ = headers.TryAddWithoutValidation("If-Range", range.EntityTag);
    }

    private static ApkHeaders Headers(HttpResponseMessage response)
    {
        ContentRangeHeaderValue? contentRange = response.Content.Headers.ContentRange;
        return new ApkHeaders
        {
            EntityTag = response.Headers.ETag?.ToString(),
            Length = response.Content.Headers.ContentLength,
            RangeStart = contentRange?.From,
            RangeEnd = contentRange?.To,
            RangeTotal = contentRange?.Length,
        };
    }

    private static ApkResponse Failure(HttpResponseMessage response, TimeSpan? retryAfter)
    {
        using (response)
        {
            return (int)response.StatusCode switch
            {
                416 => ApkResponse.RangeNotSatisfiable(),
                403 or 429 when retryAfter is not null => ApkResponse.Failed(RetryCategory.RateLimited, retryAfter),
                429 => ApkResponse.Failed(RetryCategory.RateLimited),
                >= 400 and < 500 => ApkResponse.Failed(RetryCategory.ClientError),
                >= 500 => ApkResponse.Failed(RetryCategory.ServerError),
                _ => ApkResponse.Failed(RetryCategory.InvalidResponse),
            };
        }
    }

    private bool IsRepositoryAsset(Uri uri)
    {
        return GitHubHttp.IsAllowed(uri)
            && string.Equals(uri.IdnHost, "github.com", StringComparison.OrdinalIgnoreCase)
            && uri.AbsolutePath.StartsWith(_downloadsPath, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<ApkResponse> ReadAsync(HttpResponseMessage response, TimeSpan? retryAfter, CancellationToken cancellationToken)
    {
        ApkResponseStatus status = (int)response.StatusCode switch
        {
            200 => ApkResponseStatus.Full,
            206 => ApkResponseStatus.Partial,
            _ => ApkResponseStatus.Failed,
        };
        if (status == ApkResponseStatus.Failed)
        {
            return Failure(response, retryAfter);
        }

        Stream body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return Wrap(status, body, response);
    }

    private ApkResponse Wrap(ApkResponseStatus status, Stream body, HttpResponseMessage response)
    {
        StallGuardStream? guarded = new(body, _time, _stallTimeout);
        try
        {
            ApkResponse opened = ApkResponse.WithBody(status, guarded, Headers(response), response);
            guarded = null;
            return opened;
        }
        finally
        {
            guarded?.Dispose();
        }
    }

    /// <summary>A read-only body that fails with an <see cref="IOException"/> when a read gets no byte for the stall timeout.</summary>
    /// <param name="inner">The body of the response.</param>
    /// <param name="time">The clock for the timeout.</param>
    /// <param name="stallTimeout">How long a read can get no byte.</param>
    private sealed class StallGuardStream(Stream inner, TimeProvider time, TimeSpan stallTimeout) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            using CancellationTokenSource stall = new(stallTimeout, time);
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, stall.Token);
            try
            {
                return await inner.ReadAsync(buffer, linked.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                throw new IOException("The server stopped sending the APK.", exception);
            }
            catch (HttpRequestException exception)
            {
                throw new IOException("The connection failed while Kynex read the APK.", exception);
            }
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await inner.DisposeAsync().ConfigureAwait(false);
            await base.DisposeAsync().ConfigureAwait(false);
        }
    }
}
