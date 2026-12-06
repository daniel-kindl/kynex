using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

public sealed class GitHubFailureTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private readonly Ed25519TestSigner _signer = new();
    private readonly FakeGitHub _github = new();
    private readonly ManualTimeProvider _time = new(Start);
    private readonly GitHubReleaseSource _source;

    public GitHubFailureTests()
    {
        _source = new GitHubReleaseSource(_github, _signer.Trust, _time);
        _github.Publish(_signer, "1.1.0", 11, 1, new LedgerFields(1, Start));
        _github.Publish(_signer, "1.2.0", 12, 2, new LedgerFields(1, Start));
    }

    [Theory]
    [InlineData(500, RetryCategory.ServerError)]
    [InlineData(502, RetryCategory.ServerError)]
    [InlineData(403, RetryCategory.ClientError)]
    [InlineData(404, RetryCategory.ClientError)]
    [InlineData(422, RetryCategory.ClientError)]
    [InlineData(200, RetryCategory.InvalidResponse)]
    public async Task MapsAFailedListToItsCategoryAsync(int status, RetryCategory expected)
    {
        _github.Override = _ => FakeGitHub.Respond((HttpStatusCode)status, Encoding.UTF8.GetBytes(/*lang=json*/ "{\"message\":\"synthetic\"}"));

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(SourceStatus.Failed, result.Status);
        Assert.Equal(expected, result.Failure);
    }

    [Fact]
    public async Task AForbiddenAnswerWithRemainingRequestsIsAClientErrorAsync()
    {
        _github.Override = _ =>
        {
            HttpResponseMessage response = FakeGitHub.Respond(HttpStatusCode.Forbidden, []);
            response.Headers.Add("X-RateLimit-Remaining", "5");
            response.Headers.Add("X-RateLimit-Reset", Start.AddMinutes(20).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
            return response;
        };

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(RetryCategory.ClientError, result.Failure);
    }

    [Fact]
    public async Task RefusesADeclaredOversizedBodyBeforeItReadsItAsync()
    {
        _github.Override = _ =>
        {
            HttpResponseMessage response = new(HttpStatusCode.OK) { Content = new StreamContent(new UnreadableStream()) };
            response.Content.Headers.ContentLength = 3L * 1024 * 1024;
            return response;
        };

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(RetryCategory.InvalidResponse, result.Failure);
    }

    [Fact]
    public async Task APrimaryRateLimitWaitsForTheResetAsync()
    {
        _github.Override = _ =>
        {
            HttpResponseMessage response = FakeGitHub.Respond(HttpStatusCode.Forbidden, []);
            response.Headers.Add("X-RateLimit-Remaining", "0");
            response.Headers.Add("X-RateLimit-Reset", Start.AddMinutes(20).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
            return response;
        };

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(RetryCategory.RateLimited, result.Failure);
        Assert.Equal(TimeSpan.FromMinutes(20), result.RetryAfter);
    }

    [Theory]
    [InlineData(429)]
    [InlineData(403)]
    public async Task ASecondaryRateLimitWaitsForRetryAfterAsync(int status)
    {
        _github.Override = _ =>
        {
            HttpResponseMessage response = FakeGitHub.Respond((HttpStatusCode)status, []);
            response.Headers.Add("Retry-After", "120");
            return response;
        };

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(RetryCategory.RateLimited, result.Failure);
        Assert.Equal(TimeSpan.FromSeconds(120), result.RetryAfter);
    }

    [Fact]
    public async Task ANetworkFailureIsOfflineAsync()
    {
        _github.Override = _ => throw new HttpRequestException("synthetic network failure");

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(RetryCategory.Offline, result.Failure);
    }

    [Fact]
    public async Task ATimeoutIsOfflineAsync()
    {
        _github.Override = _ => throw new TaskCanceledException("synthetic timeout");

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(RetryCategory.Offline, result.Failure);
    }

    [Fact]
    public async Task ACancelledCheckStopsAsync()
    {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _source.ListReleasesAsync(cached: null, cancellation.Token));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefusesAnOversizedListAsync(bool declared)
    {
        byte[] body = Encoding.UTF8.GetBytes("[" + new string(' ', 2 * 1024 * 1024) + "]");
        _github.Override = _ =>
        {
            HttpResponseMessage response = new(HttpStatusCode.OK) { Content = declared ? new ByteArrayContent(body) : new StreamContent(new System.IO.MemoryStream(body)) };
            if (!declared)
            {
                response.Content.Headers.ContentLength = null;
            }

            return response;
        };

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(RetryCategory.InvalidResponse, result.Failure);
    }

    [Theory]
    [InlineData(/*lang=json*/ "{\"not\":\"a list\"}")]
    [InlineData("[")]
    [InlineData(/*lang=json*/ "[{\"tag_name\":\"v1.0.0\"}]")]
    [InlineData(/*lang=json*/ "[{\"url\":null,\"x\":\"https://api.github.com/repos/daniel-kindl/kynex/releases/1\",\"tag_name\":\"v1.0.0\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"a.apk\",\"size\":1,\"state\":\"uploaded\",\"digest\":null,\"browser_download_url\":\"https://github.com/daniel-kindl/kynex/releases/download/v1.0.0/a.apk\"}]}]")]
    [InlineData(/*lang=json*/ "[{\"url\":\"https://api.github.com/repos/daniel-kindl/kynex/releases/1\",\"tag_name\":null,\"x\":\"v1.0.0\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"a.apk\",\"size\":1,\"state\":\"uploaded\",\"digest\":null,\"browser_download_url\":\"https://github.com/daniel-kindl/kynex/releases/download/v1.0.0/a.apk\"}]}]")]
    [InlineData(/*lang=json*/ "[{\"url\":\"https://api.github.com/repos/daniel-kindl/kynex/releases/1\",\"tag_name\":\"v1.0.0\",\"draft\":null,\"x\":false,\"prerelease\":false,\"assets\":[{\"name\":\"a.apk\",\"size\":1,\"state\":\"uploaded\",\"digest\":null,\"browser_download_url\":\"https://github.com/daniel-kindl/kynex/releases/download/v1.0.0/a.apk\"}]}]")]
    [InlineData(/*lang=json*/ "[{\"url\":\"https://api.github.com/repos/daniel-kindl/kynex/releases/1\",\"tag_name\":\"v1.0.0\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":null,\"x\":\"a.apk\",\"size\":1,\"state\":\"uploaded\",\"digest\":null,\"browser_download_url\":\"https://github.com/daniel-kindl/kynex/releases/download/v1.0.0/a.apk\"}]}]")]
    [InlineData(/*lang=json*/ "[{\"url\":\"https://api.github.com/repos/daniel-kindl/kynex/releases/1\",\"tag_name\":\"v1.0.0\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"a.apk\",\"size\":1,\"state\":\"uploaded\",\"digest\":null,\"browser_download_url\":null,\"x\":\"https://github.com/daniel-kindl/kynex/releases/download/v1.0.0/a.apk\"}]}]")]
    [InlineData(/*lang=json*/ "[{\"url\":\"https://api.github.com/repos/daniel-kindl/kynex/releases/1\",\"tag_name\":\"v1.0.0\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"name\":\"a.apk\",\"size\":null,\"x\":1,\"state\":\"uploaded\",\"digest\":null,\"browser_download_url\":\"https://github.com/daniel-kindl/kynex/releases/download/v1.0.0/a.apk\"}]}]")]
    public async Task RefusesAListThatIsNotInTheApiShapeAsync(string body)
    {
        _github.Override = _ => FakeGitHub.Respond(HttpStatusCode.OK, Encoding.UTF8.GetBytes(body));

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(RetryCategory.InvalidResponse, result.Failure);
    }

    public void Dispose()
    {
        _source.Dispose();
        _github.Dispose();
    }
}
