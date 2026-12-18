using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>R21: the APK download over HTTPS from github.com, with the size and digest checks.</summary>
public sealed class GitHubApkDownloadTests : IDisposable
{
    private static readonly byte[] Apk = [.. Enumerable(100_000)];
    private static readonly Uri ApkUrl = new("https://github.com/daniel-kindl/kynex/releases/download/v0.3.0/kynex-0.3.0.apk");

    private readonly FakeGitHub _github = new();
    private readonly HttpClient _client;
    private readonly GitHubUpdateSource _source;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "kynex-download-tests", Guid.NewGuid().ToString("N"));

    public GitHubApkDownloadTests()
    {
        _ = Directory.CreateDirectory(_directory);
        _client = new HttpClient(_github);
        _source = new GitHubUpdateSource(_client, "0.2.0");
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private string ApkPath => Path.Combine(_directory, "kynex-update.apk");

    public void Dispose()
    {
        _client.Dispose();
        _github.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task TheApkIsSavedWithItsProgress()
    {
        _github.Answer(Apk);
        List<double> progress = [];

        DownloadOutcome outcome = await _source.DownloadAsync(Asset(), ApkPath, new Recorder(progress), Cancel);

        Assert.Equal(DownloadOutcome.Done, outcome);
        Assert.Equal(Apk, await File.ReadAllBytesAsync(ApkPath, Cancel));
        Assert.NotEmpty(progress);
        Assert.Equal(1.0, progress[^1]);
        HttpRequestMessage request = Assert.Single(_github.Requests);
        Assert.Equal(ApkUrl, request.RequestUri);
        Assert.Null(request.Headers.Authorization);
    }

    [Fact]
    public async Task TheRightDigestPasses()
    {
        _github.Answer(Apk);

        Assert.Equal(DownloadOutcome.Done, await _source.DownloadAsync(Asset(sha256: Convert.ToHexStringLower(SHA256.HashData(Apk))), ApkPath, new Recorder([]), Cancel));
    }

    [Fact]
    public async Task AWrongDigestIsAMismatch()
    {
        _github.Answer(Apk);

        Assert.Equal(DownloadOutcome.Mismatch, await _source.DownloadAsync(Asset(sha256: new string('0', 64)), ApkPath, new Recorder([]), Cancel));
    }

    [Fact]
    public async Task AShortFileIsAMismatch()
    {
        _github.Answer(Apk[..^1]);

        Assert.Equal(DownloadOutcome.Mismatch, await _source.DownloadAsync(Asset(), ApkPath, new Recorder([]), Cancel));
    }

    [Fact]
    public async Task ALongFileIsAMismatchAndNeverWrittenPastTheSize()
    {
        _github.Answer([.. Apk, 1, 2, 3]);

        Assert.Equal(DownloadOutcome.Mismatch, await _source.DownloadAsync(Asset(), ApkPath, new Recorder([]), Cancel));
        Assert.True(!File.Exists(ApkPath) || new FileInfo(ApkPath).Length <= Apk.Length);
    }

    [Theory]
    [InlineData("http://github.com/daniel-kindl/kynex/releases/download/v0.3.0/kynex-0.3.0.apk")]
    [InlineData("https://example.com/kynex-0.3.0.apk")]
    [InlineData("https://github.com.example.com/kynex-0.3.0.apk")]
    public async Task AnAddressThatIsNotHttpsOnGitHubIsRefusedWithoutARequest(string address)
    {
        DownloadOutcome outcome = await _source.DownloadAsync(Asset() with { DownloadUrl = new Uri(address) }, ApkPath, new Recorder([]), Cancel);

        Assert.Equal(DownloadOutcome.Failed, outcome);
        Assert.Empty(_github.Requests);
    }

    /// <summary>Review finding: each redirect is checked before Kynex follows it (R23).</summary>
    [Fact]
    public async Task ARedirectToTheGitHubAssetHostIsFollowed()
    {
        _github.Redirect("https://release-assets.githubusercontent.com/github-production-release-asset/1/kynex-0.3.0.apk?sig=x");
        _github.Answer(Apk);

        Assert.Equal(DownloadOutcome.Done, await _source.DownloadAsync(Asset(), ApkPath, new Recorder([]), Cancel));
        Assert.Equal(2, _github.Requests.Count);
        Assert.Equal("release-assets.githubusercontent.com", _github.Requests[1].RequestUri!.Host);
        Assert.Null(_github.Requests[1].Headers.Authorization);
    }

    [Theory]
    [InlineData("https://example.com/kynex-0.3.0.apk")]
    [InlineData("http://release-assets.githubusercontent.com/kynex-0.3.0.apk")]
    [InlineData("https://githubusercontent.com.example.com/kynex-0.3.0.apk")]
    [InlineData("/relative/kynex-0.3.0.apk")]
    public async Task ARedirectAwayFromGitHubIsRefusedWithoutARequest(string location)
    {
        _github.Redirect(location);

        Assert.Equal(DownloadOutcome.Failed, await _source.DownloadAsync(Asset(), ApkPath, new Recorder([]), Cancel));
        _ = Assert.Single(_github.Requests);
    }

    [Fact]
    public async Task TooManyRedirectsFail()
    {
        for (int index = 0; index < 6; index++)
        {
            _github.Redirect("https://github.com/daniel-kindl/kynex/releases/download/v0.3.0/kynex-0.3.0.apk");
        }

        Assert.Equal(DownloadOutcome.Failed, await _source.DownloadAsync(Asset(), ApkPath, new Recorder([]), Cancel));
        Assert.Equal(5, _github.Requests.Count);
    }

    [Fact]
    public async Task AnHttpErrorIsAFailedDownload()
    {
        _github.Answer(HttpStatusCode.NotFound, "gone");

        Assert.Equal(DownloadOutcome.Failed, await _source.DownloadAsync(Asset(), ApkPath, new Recorder([]), Cancel));
    }

    [Fact]
    public async Task ANetworkFailureIsAFailedDownload()
    {
        _github.FailNetwork();

        Assert.Equal(DownloadOutcome.Failed, await _source.DownloadAsync(Asset(), ApkPath, new Recorder([]), Cancel));
    }

    [Fact]
    public async Task ABrokenStreamIsAFailedDownload()
    {
        _github.AnswerBroken(Apk[..1000]);

        Assert.Equal(DownloadOutcome.Failed, await _source.DownloadAsync(Asset(), ApkPath, new Recorder([]), Cancel));
    }

    [Fact]
    public async Task ACancelStopsTheDownload()
    {
        _github.Answer(Apk);
        using CancellationTokenSource cancel = new();
        await cancel.CancelAsync();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _source.DownloadAsync(Asset(), ApkPath, new Recorder([]), cancel.Token));
    }

    private static ReleaseAsset Asset(string? sha256 = null)
    {
        return new ReleaseAsset("kynex-0.3.0.apk", ApkUrl, Apk.Length, sha256);
    }

    private static IEnumerable<byte> Enumerable(int count)
    {
        for (int index = 0; index < count; index++)
        {
            yield return (byte)(index * 31);
        }
    }

    private sealed class Recorder(List<double> values) : IProgress<double>
    {
        public void Report(double value)
        {
            values.Add(value);
        }
    }
}
