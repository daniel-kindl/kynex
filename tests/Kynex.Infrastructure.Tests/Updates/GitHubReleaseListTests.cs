using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

public sealed class GitHubReleaseListTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private readonly Ed25519TestSigner _signer = new();
    private readonly FakeGitHub _github = new();
    private readonly ManualTimeProvider _time = new(Start);
    private readonly GitHubReleaseSource _source;

    public GitHubReleaseListTests()
    {
        _source = new GitHubReleaseSource(_github, _signer.Trust, _time);
        _github.Publish(_signer, "1.1.0", 11, 1, new LedgerFields(1, Start));
        _github.Publish(_signer, "1.2.0", 12, 2, new LedgerFields(1, Start));
    }

    [Fact]
    public async Task ListsReleasesWithNoCredentialsAsync()
    {
        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        HttpRequestMessage request = Assert.Single(_github.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(FakeGitHub.ListUri, request.RequestUri!.AbsoluteUri);
        Assert.Null(request.Headers.Authorization);
        Assert.False(request.Headers.Contains("Authorization"));
        Assert.Equal("application/vnd.github+json", Assert.Single(request.Headers.Accept).MediaType);
        Assert.Equal("2022-11-28", Assert.Single(request.Headers.GetValues("X-GitHub-Api-Version")));
        Assert.Equal("Kynex-Updater", Assert.Single(request.Headers.UserAgent).Product!.Name);
        Assert.Empty(request.Headers.IfNoneMatch);
        Assert.Equal(SourceStatus.Fetched, result.Status);
        Assert.Equal(FakeGitHub.Tag(_github.ReleasesBody()), result.Value!.Cache!.EntityTag);
    }

    [Fact]
    public async Task ReadsTheLiveReleaseShapeAsync()
    {
        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(["v1.2.0", "v1.1.0"], result.Value!.Releases.Select(release => release.Tag), StringComparer.Ordinal);
        PublishedRelease newest = result.Value.Releases[0];
        Assert.False(newest.IsDraft);
        Assert.False(newest.IsPrerelease);
        Assert.StartsWith(FakeGitHub.API_ROOT + "/releases/", newest.ApiUri.AbsoluteUri, StringComparison.Ordinal);
        ReleaseAsset apk = newest.Assets[0];
        Assert.Equal(MetadataFixtures.ApkName("1.2.0"), apk.Name);
        Assert.Equal(MetadataFixtures.ApkSize("1.2.0"), apk.Size);
        Assert.True(apk.IsUploaded);
        Assert.Equal("sha256:" + MetadataFixtures.ApkSha256("1.2.0"), apk.Digest);
        Assert.Equal(new Uri(FakeGitHub.DownloadUri("v1.2.0", apk.Name)), apk.DownloadUri);
        Assert.Empty(ReleaseCatalog.Read(result.Value.Releases, _signer.Trust).Rejected);
    }

    [Fact]
    public async Task ReadsTheReleaseNotesAndKeepsThemInTheCacheAsync()
    {
        SourceResult<ReleaseList> first = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        SourceResult<ReleaseList> second = await _source.ListReleasesAsync(first.Value!.Cache, CancellationToken.None);

        Assert.Equal("Synthetic release notes.", first.Value.Releases[0].Notes);
        Assert.Equal(SourceStatus.NotModified, second.Status);
        Assert.Equal("Synthetic release notes.", second.Value!.Releases[0].Notes);
    }

    [Fact]
    public async Task AReleaseWithNoNotesHasEmptyNotesAsync()
    {
        _github.AddRaw(new System.Text.Json.Nodes.JsonObject
        {
            ["url"] = FakeGitHub.API_ROOT + "/releases/9",
            ["tag_name"] = "v1.3.0",
            ["draft"] = false,
            ["prerelease"] = false,
            ["assets"] = new System.Text.Json.Nodes.JsonArray(),
            ["body"] = null,
        });

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(string.Empty, result.Value!.Releases.Single(release => string.Equals(release.Tag, "v1.3.0", StringComparison.Ordinal)).Notes);
    }

    [Fact]
    public async Task AnUnchangedListAnswersFromTheCacheAsync()
    {
        SourceResult<ReleaseList> first = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        SourceResult<ReleaseList> second = await _source.ListReleasesAsync(first.Value!.Cache, CancellationToken.None);

        Assert.Equal(first.Value.Cache!.EntityTag, _github.Requests[1].Headers.IfNoneMatch.Single().ToString());
        Assert.Equal(SourceStatus.NotModified, second.Status);
        Assert.Equal(["v1.2.0", "v1.1.0"], second.Value!.Releases.Select(release => release.Tag), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ReadsTheNextPageOnTheApiHostAsync()
    {
        const string NEXT_PAGE = "https://api.github.com/repositories/42/releases?per_page=100&page=2";
        _github.Override = request => request.RequestUri!.AbsoluteUri switch
        {
            var uri when string.Equals(uri, FakeGitHub.ListUri, StringComparison.Ordinal) && request.Headers.IfNoneMatch.Count > 0 => FakeGitHub.Respond(HttpStatusCode.NotModified, []),
            var uri when string.Equals(uri, FakeGitHub.ListUri, StringComparison.Ordinal) => FakeGitHub.WithLink(FakeGitHub.Page("v1.3.0"), NEXT_PAGE),
            var uri when string.Equals(uri, NEXT_PAGE, StringComparison.Ordinal) => FakeGitHub.Page("v1.0.0"),
            _ => null,
        };

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(["v1.3.0", "v1.0.0"], result.Value!.Releases.Select(release => release.Tag), StringComparer.Ordinal);
        Assert.Equal(NEXT_PAGE, _github.Requests[1].RequestUri!.AbsoluteUri);
        SourceResult<ReleaseList> cached = await _source.ListReleasesAsync(result.Value.Cache, CancellationToken.None);
        Assert.Equal(SourceStatus.NotModified, cached.Status);
        Assert.Equal(["v1.3.0", "v1.0.0"], cached.Value!.Releases.Select(release => release.Tag), StringComparer.Ordinal);
        Assert.Equal(3, _github.Requests.Count);
    }

    [Fact]
    public async Task StopsAfterThreePagesAsync()
    {
        _github.Override = _ => FakeGitHub.WithLink(FakeGitHub.Page("v1." + _github.Requests.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".0"), "https://api.github.com/repositories/42/releases?page=" + _github.Requests.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(3, _github.Requests.Count);
        Assert.Equal(3, result.Value!.Releases.Count);
    }

    [Theory]
    [InlineData("https://api.example.com/repositories/42/releases?page=2")]
    [InlineData("http://api.github.com/repositories/42/releases?page=2")]
    [InlineData("https://github.com/daniel-kindl/kynex/releases?page=2")]
    public async Task RefusesANextPageOffTheApiHostAsync(string next)
    {
        _github.Override = _ => FakeGitHub.WithLink(FakeGitHub.Page("v1.3.0"), next);

        SourceResult<ReleaseList> result = await _source.ListReleasesAsync(cached: null, CancellationToken.None);

        Assert.Equal(SourceStatus.Failed, result.Status);
        Assert.Equal(RetryCategory.InvalidResponse, result.Failure);
        _ = Assert.Single(_github.Requests);
    }

    public void Dispose()
    {
        _source.Dispose();
        _github.Dispose();
    }
}
