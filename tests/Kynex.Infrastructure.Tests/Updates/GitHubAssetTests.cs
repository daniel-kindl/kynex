using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

public sealed class GitHubAssetTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private readonly Ed25519TestSigner _signer = new();
    private readonly FakeGitHub _github = new();
    private readonly ManualTimeProvider _time = new(Start);
    private readonly GitHubReleaseSource _source;

    public GitHubAssetTests()
    {
        _source = new GitHubReleaseSource(_github, _signer.Trust, _time);
        _github.Publish(_signer, "1.1.0", 11, 1, new LedgerFields(1, Start));
        _github.Publish(_signer, "1.2.0", 12, 2, new LedgerFields(1, Start));
    }

    [Fact]
    public async Task ReadsTheLiveLedgerAsRawContentAsync()
    {
        _github.LiveLedger = _signer.SignedEnvelope(new LedgerFields(2, Start));

        SourceResult<byte[]> first = await _source.GetLiveLedgerAsync(entityTag: null, CancellationToken.None);
        SourceResult<byte[]> second = await _source.GetLiveLedgerAsync(first.EntityTag, CancellationToken.None);

        HttpRequestMessage request = _github.Requests[0];
        Assert.Equal(FakeGitHub.LedgerUri, request.RequestUri!.AbsoluteUri);
        Assert.Equal("application/vnd.github.raw+json", Assert.Single(request.Headers.Accept).MediaType);
        Assert.Null(request.Headers.Authorization);
        Assert.Equal(SourceStatus.Fetched, first.Status);
        Assert.Equal(_github.LiveLedger, first.Value);
        Assert.Equal(FakeGitHub.Tag(_github.LiveLedger), first.EntityTag);
        Assert.Equal(SourceStatus.NotModified, second.Status);
    }

    [Fact]
    public async Task AMissingLiveLedgerIsNotFoundAsync()
    {
        SourceResult<byte[]> result = await _source.GetLiveLedgerAsync(entityTag: null, CancellationToken.None);

        Assert.Equal(SourceStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task DownloadsAnAssetThroughTheAssetHostAsync()
    {
        ReleaseAsset manifest = (await ListAsync())[0].Assets[1];

        SourceResult<byte[]> result = await _source.GetAssetAsync(manifest, UpdateManifest.MaxBytes, CancellationToken.None);

        Assert.Equal(SourceStatus.Fetched, result.Status);
        Assert.Equal(manifest.Size, result.Value!.Length);
        HttpRequestMessage hop = _github.Requests[^1];
        Assert.StartsWith(FakeGitHub.ASSET_HOST, hop.RequestUri!.AbsoluteUri, StringComparison.Ordinal);
        Assert.Null(hop.Headers.Authorization);
        Assert.False(hop.Headers.Contains("X-GitHub-Api-Version"));
    }

    [Theory]
    [InlineData("https://example.com/asset")]
    [InlineData("http://release-assets.githubusercontent.com/asset")]
    [InlineData("https://release-assets.githubusercontent.com.example.com/asset")]
    public async Task RefusesARedirectOffTheAllowedHostsAsync(string location)
    {
        ReleaseAsset manifest = (await ListAsync())[0].Assets[1];
        _github.Override = _ => FakeGitHub.Redirect(location);

        SourceResult<byte[]> result = await _source.GetAssetAsync(manifest, UpdateManifest.MaxBytes, CancellationToken.None);

        Assert.Equal(RetryCategory.InvalidResponse, result.Failure);
        Assert.DoesNotContain(_github.Requests, request => string.Equals(request.RequestUri!.AbsoluteUri, location, StringComparison.Ordinal));
    }

    [Fact]
    public async Task RefusesTooManyRedirectsAsync()
    {
        ReleaseAsset manifest = (await ListAsync())[0].Assets[1];
        _github.Requests.Clear();
        _github.Override = _ => FakeGitHub.Redirect(FakeGitHub.ASSET_HOST + _github.Requests.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));

        SourceResult<byte[]> result = await _source.GetAssetAsync(manifest, UpdateManifest.MaxBytes, CancellationToken.None);

        Assert.Equal(RetryCategory.InvalidResponse, result.Failure);
        Assert.Equal(6, _github.Requests.Count);
    }

    [Theory]
    [InlineData("https://example.com/kynex-manifest.json")]
    [InlineData("https://api.github.com/daniel-kindl/kynex/releases/download/v1.2.0/kynex-manifest.json")]
    [InlineData("https://github.com/someone/kynex/releases/download/v1.2.0/kynex-manifest.json")]
    public async Task RefusesAnAssetOffTheReleasesOfTheRepositoryWithNoRequestAsync(string location)
    {
        ReleaseAsset manifest = (await ListAsync())[0].Assets[1] with { DownloadUri = new Uri(location) };
        _github.Requests.Clear();

        SourceResult<byte[]> result = await _source.GetAssetAsync(manifest, UpdateManifest.MaxBytes, CancellationToken.None);

        Assert.Equal(RetryCategory.InvalidResponse, result.Failure);
        Assert.Empty(_github.Requests);
    }

    [Fact]
    public async Task RefusesAnOversizedAssetAsync()
    {
        ReleaseAsset manifest = (await ListAsync())[0].Assets[1];

        SourceResult<byte[]> result = await _source.GetAssetAsync(manifest, 16, CancellationToken.None);

        Assert.Equal(RetryCategory.InvalidResponse, result.Failure);
    }

    [Fact]
    public async Task AMissingAssetIsNotFoundAsync()
    {
        ReleaseAsset manifest = (await ListAsync())[0].Assets[1] with { DownloadUri = new Uri(FakeGitHub.DownloadUri("v9.9.9", ReleaseCatalog.ManifestAssetName)) };

        SourceResult<byte[]> result = await _source.GetAssetAsync(manifest, UpdateManifest.MaxBytes, CancellationToken.None);

        Assert.Equal(SourceStatus.NotFound, result.Status);
    }

    public void Dispose()
    {
        _source.Dispose();
        _github.Dispose();
    }
    private async Task<System.Collections.Generic.IReadOnlyList<PublishedRelease>> ListAsync()
    {
        return (await _source.ListReleasesAsync(cached: null, CancellationToken.None).ConfigureAwait(false)).Value!.Releases;
    }
}
