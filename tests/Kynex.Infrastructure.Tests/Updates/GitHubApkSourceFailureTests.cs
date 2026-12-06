using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>UPD-F01: the failure categories of the APK request, the host checks and the stall timeout.</summary>
public sealed class GitHubApkSourceFailureTests : IAsyncDisposable
{
    private readonly ApkSourceHarness _h = new();

    public ValueTask DisposeAsync()
    {
        return _h.DisposeAsync();
    }

    [Theory]
    [InlineData(404, RetryCategory.ClientError)]
    [InlineData(403, RetryCategory.ClientError)]
    [InlineData(500, RetryCategory.ServerError)]
    [InlineData(503, RetryCategory.ServerError)]
    [InlineData(429, RetryCategory.RateLimited)]
    [InlineData(204, RetryCategory.InvalidResponse)]
    public async Task AStatusBecomesARetryCategoryAsync(int status, RetryCategory expected)
    {
        _h.GitHub.Override = _ => FakeGitHub.Respond((HttpStatusCode)status, []);

        ApkResponse response = await _h.OpenAsync();

        Assert.Equal(ApkResponseStatus.Failed, response.Status);
        Assert.Equal(expected, response.Failure);
    }

    private static readonly TimeSpan s_realLimit = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task ARateLimitKeepsTheRetryAfterAsync()
    {
        _h.GitHub.Override = _ =>
        {
            HttpResponseMessage limited = FakeGitHub.Respond(HttpStatusCode.TooManyRequests, []);
            limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(90));
            return limited;
        };

        ApkResponse response = await _h.OpenAsync();

        Assert.Equal(RetryCategory.RateLimited, response.Failure);
        Assert.Equal(TimeSpan.FromSeconds(90), response.RetryAfter);
    }

    [Fact]
    public async Task ANetworkFailureIsOfflineAsync()
    {
        _h.GitHub.Override = _ => throw new HttpRequestException("synthetic network failure");

        ApkResponse response = await _h.OpenAsync();

        Assert.Equal(RetryCategory.Offline, response.Failure);
    }

    [Theory]
    [InlineData("https://example.com/kynex.apk")]
    [InlineData("http://release-assets.githubusercontent.com/kynex.apk")]
    public async Task ARedirectToAHostThatIsNotAllowedIsRefusedAsync(string location)
    {
        _h.GitHub.Override = request => IsDownloadHost(request) ? FakeGitHub.Redirect(location) : null;

        ApkResponse response = await _h.OpenAsync();

        Assert.Equal(RetryCategory.InvalidResponse, response.Failure);
        _ = Assert.Single(_h.GitHub.Requests);
    }

    [Theory]
    [InlineData("https://github.com/someone/else/releases/download/v1.2.0/kynex.apk")]
    [InlineData("https://objects.githubusercontent.com/kynex.apk")]
    [InlineData("http://github.com/daniel-kindl/kynex/releases/download/v1.2.0/kynex.apk")]
    public async Task AnAssetOutsideTheRepositoryIsNotRequestedAsync(string address)
    {
        ApkResponse response = await _h.OpenAsync(_h.Asset with { DownloadUri = new Uri(address) }, range: null, TestContext.Current.CancellationToken);

        Assert.Equal(RetryCategory.InvalidResponse, response.Failure);
        Assert.Empty(_h.GitHub.Requests);
    }

    [Fact]
    public async Task ABodyThatStopsSendingThrowsAnIOExceptionAsync()
    {
        _h.GitHub.Override = request => IsDownloadHost(request)
            ? null
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StallingStream()) };

        ApkResponse response = await _h.OpenAsync();
        Task<byte[]> read = ApkSourceHarness.ReadAllAsync(response.Body!);

        // The stall timeout runs on the clock of the source, which moves only when the test moves it. A real time limit makes
        // a read with no stall guard fail the test, and not hang the run.
        long limit = TimeProvider.System.GetTimestamp();
        while (_h.Time.ActiveTimers == 0 && !read.IsCompleted && TimeProvider.System.GetElapsedTime(limit) < s_realLimit)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, TestContext.Current.CancellationToken);
        }

        _h.Time.Advance(ApkSourceHarness.StallTimeout);

        _ = await Assert.ThrowsAnyAsync<IOException>(() => read.WaitAsync(s_realLimit, TimeProvider.System, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TheCancellationOfTheCallerThrowsAsync()
    {
        using CancellationTokenSource cancel = new();
        await cancel.CancelAsync();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _h.OpenAsync(_h.Asset, range: null, cancel.Token));
    }

    private static bool IsDownloadHost(HttpRequestMessage request)
    {
        return string.Equals(request.RequestUri!.Host, "github.com", StringComparison.Ordinal);
    }

    private sealed class StallingStream : Stream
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
            throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            return 0;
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
    }
}
