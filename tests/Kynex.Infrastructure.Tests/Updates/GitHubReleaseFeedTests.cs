using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>R20 and R23: one unauthenticated request for the latest release of the repository.</summary>
public sealed class GitHubReleaseFeedTests : IDisposable
{
    private const string LATEST = """
        {
          "tag_name": "v0.3.0",
          "draft": false,
          "prerelease": false,
          "body": "Notes",
          "assets": [
            {
              "name": "kynex-0.3.0.apk",
              "state": "uploaded",
              "size": 31457280,
              "digest": "sha256:ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef0123456789",
              "browser_download_url": "https://github.com/daniel-kindl/kynex/releases/download/v0.3.0/kynex-0.3.0.apk"
            },
            {
              "name": "notes.txt",
              "state": "starter",
              "size": 10,
              "browser_download_url": "https://github.com/daniel-kindl/kynex/releases/download/v0.3.0/notes.txt"
            }
          ]
        }
        """;

    private readonly FakeGitHub _github = new();
    private readonly HttpClient _client;
    private readonly GitHubUpdateSource _source;

    public GitHubReleaseFeedTests()
    {
        _client = new HttpClient(_github);
        _source = new GitHubUpdateSource(_client, "0.2.0");
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
    }

    [Fact]
    public async Task TheLatestReleaseIsReadWithItsUploadedAssets()
    {
        _github.Answer(HttpStatusCode.OK, LATEST);

        PublishedRelease? release = await _source.GetLatestAsync(Cancel);

        Assert.NotNull(release);
        Assert.Equal("v0.3.0", release.Tag);
        Assert.False(release.IsDraft);
        Assert.False(release.IsPrerelease);
        ReleaseAsset apk = Assert.Single(release.Assets);
        Assert.Equal("kynex-0.3.0.apk", apk.Name);
        Assert.Equal(31457280, apk.Size);
        Assert.Equal("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789", apk.Sha256);
        Assert.Equal(new Uri("https://github.com/daniel-kindl/kynex/releases/download/v0.3.0/kynex-0.3.0.apk"), apk.DownloadUrl);
    }

    [Fact]
    public async Task TheRequestGoesOnlyToTheRepositoryWithNoCredential()
    {
        _github.Answer(HttpStatusCode.OK, LATEST);

        _ = await _source.GetLatestAsync(Cancel);

        HttpRequestMessage request = Assert.Single(_github.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://api.github.com/repos/daniel-kindl/kynex/releases/latest"), request.RequestUri);
        Assert.Null(request.Headers.Authorization);
        Assert.Equal("Kynex/0.2.0", request.Headers.UserAgent.ToString());
        Assert.Contains(request.Headers.Accept, static accept => string.Equals(accept.MediaType, "application/vnd.github+json", StringComparison.Ordinal));
        Assert.Null(request.Content);
    }

    [Fact]
    public async Task NoReleaseIsNoUpdate()
    {
        _github.Answer(HttpStatusCode.NotFound, """{"message":"Not Found"}""");

        Assert.Null(await _source.GetLatestAsync(Cancel));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "{}")]
    [InlineData(HttpStatusCode.Forbidden, """{"message":"API rate limit exceeded"}""")]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.OK, """{"draft":false}""")]
    [InlineData(HttpStatusCode.OK, """{"tag_name":"v0.3.0","draft":false,"prerelease":false,"assets":[{"name":"kynex-0.3.0.apk","state":"uploaded","size":"big","browser_download_url":"https://github.com/x"}]}""")]
    [InlineData(HttpStatusCode.OK, """{"tag_name":"v0.3.0","draft":false,"prerelease":false,"assets":[{"name":"kynex-0.3.0.apk","state":"uploaded","size":1,"browser_download_url":"not a url"}]}""")]
    public async Task AFailedOrUnreadableAnswerIsAFailedCheck(HttpStatusCode status, string body)
    {
        _github.Answer(status, body);

        _ = await Assert.ThrowsAsync<UpdateSourceException>(() => _source.GetLatestAsync(Cancel));
    }

    [Fact]
    public async Task ANetworkFailureIsAFailedCheck()
    {
        _github.FailNetwork();

        _ = await Assert.ThrowsAsync<UpdateSourceException>(() => _source.GetLatestAsync(Cancel));
    }

    [Fact]
    public async Task ADigestOfAnotherKindIsIgnored()
    {
        _github.Answer(HttpStatusCode.OK, LATEST.Replace("sha256:", "sha512:", StringComparison.Ordinal));

        PublishedRelease? release = await _source.GetLatestAsync(Cancel);

        Assert.Null(release!.Assets.Single().Sha256);
    }
}
