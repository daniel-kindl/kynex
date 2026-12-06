using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>AC-046, UPD-F02 and UPD-F03: a download of one APK with a validated resume and a check of the size and the SHA-256 of the signed manifest.</summary>
public sealed class UpdateDownloaderTests : IDisposable
{
    private const int SIZE = DownloadHarness.SIZE;
    private readonly DownloadHarness _h = new();

    public void Dispose()
    {
        _h.Dispose();
    }

    [Fact]
    public async Task AFullDownloadWithTheRightSizeAndHashBecomesReadyAsync()
    {
        byte[] large = SyntheticApk.Bytes(2_621_440, seed: 5);
        _h.Source.Content = large;

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(large));

        Assert.Equal(new DownloadResult(DownloadOutcome.Ready, DownloadFailure.None, large.Length), result);
        Assert.Equal(large, _h.Store.Verified);
        Assert.False(_h.Store.HasPartial);
        Assert.True(_h.Store.Record!.IsVerified);
        Assert.Equal(FakeApkSource.ENTITY_TAG, _h.Store.Record.EntityTag);
        Assert.Equal([null], _h.Source.Requests);
        Assert.Equal(("v1.2.0", result), Assert.Single(_h.Listener.Finished));
        Assert.True(_h.Progress.Count >= 3);
        Assert.Equal(new DownloadProgress(large.Length, large.Length), _h.Progress[^1]);
        Assert.True(_h.Progress.Select(progress => progress.Bytes).SequenceEqual(_h.Progress.Select(progress => progress.Bytes).Order()));
    }

    [Fact]
    public async Task AWrongHashFailsRemovesTheFileAndDoesNotRetryAsync()
    {
        _h.Source.Content = SyntheticApk.Bytes(SIZE, seed: 9);

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadOutcome.Failed, result.Outcome);
        Assert.Equal(DownloadFailure.HashMismatch, result.Failure);
        _ = Assert.Single(_h.Source.Requests);
        _h.AssertEmpty();
        Assert.Contains(("v1.2.0", CleanupReason.Failed), _h.Listener.CleanedUp);
    }

    [Fact]
    public async Task ABodyLongerThanTheManifestSizeStopsAndRemovesTheFileAsync()
    {
        _h.Source.Content = [.. _h.Apk, .. new byte[1000]];
        _h.Source.Then((_, _) => DownloadHarness.Unknown(FakeApkSource.Full(_h.Source.Content)));

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadFailure.SizeMismatch, result.Failure);
        _h.AssertEmpty();
    }

    [Fact]
    public async Task AFullResponseWithAnotherLengthWritesNothingAsync()
    {
        _h.Source.Then((_, _) => FakeApkSource.Full(_h.Apk, length: SIZE + 1));

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadFailure.SizeMismatch, result.Failure);
        _h.AssertEmpty();
    }

    [Fact]
    public async Task ANetworkFailureResumesWithRangeAndIfRangeAsync()
    {
        _h.Source.ThenBreakAfter(100_000);

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal([null, new ApkRange(100_000, FakeApkSource.ENTITY_TAG)], _h.Source.Requests);
        Assert.Equal(_h.Apk, _h.Store.Verified);
        DownloadRetry retry = Assert.Single(_h.Listener.Retries);
        Assert.Equal(new DownloadRetry("v1.2.0", 1, RetryCategory.Offline, TimeSpan.FromSeconds(2)), retry);
        Assert.Empty(_h.Listener.Restarts);
    }

    [Fact]
    public async Task ABodyThatEndsEarlyResumesAsync()
    {
        _h.Source.Then((_, _) => DownloadHarness.Unknown(FakeApkSource.Full(_h.Apk.AsSpan(0, 50_000).ToArray())));

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal(new ApkRange(50_000, FakeApkSource.ENTITY_TAG), _h.Source.Requests[1]);
        Assert.Equal(_h.Apk, _h.Store.Verified);
    }

    [Fact]
    public async Task AStopKeepsThePartialFileAndANewProcessResumesItAsync()
    {
        using CancellationTokenSource stop = new();
        _h.Source.ThenBreakAfter(120_000, stop.Cancel);

        DownloadResult first = await _h.Downloader.DownloadAsync(_h.Candidate(_h.Apk), progress: null, stop.Token);

        Assert.Equal(new DownloadResult(DownloadOutcome.Interrupted, DownloadFailure.None, 120_000), first);
        Assert.Equal(120_000, _h.Store.Record!.PartialBytes);
        Assert.Equal(_h.Apk.AsSpan(0, 120_000).ToArray(), _h.Store.Partial);

        using UpdateDownloader restarted = _h.CreateDownloader();
        DownloadResult second = await restarted.DownloadAsync(_h.Candidate(_h.Apk), progress: null, CancellationToken.None);

        Assert.Equal(DownloadOutcome.Ready, second.Outcome);
        Assert.Equal(new ApkRange(120_000, FakeApkSource.ENTITY_TAG), _h.Source.Requests[^1]);
        Assert.Equal(_h.Apk, _h.Store.Verified);
    }

    [Fact]
    public async Task AResumeUsesOnlyTheBytesThatTheRecordConfirmsAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, _h.Apk.AsSpan(0, 90_000).ToArray(), recorded: 80_000);

        DownloadResult result = await _h.DownloadAsync(candidate);

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal(new ApkRange(80_000, FakeApkSource.ENTITY_TAG), _h.Source.Requests[0]);
    }

    public static TheoryData<string, DownloadRestart> Restarts => new()
    {
        { "full", DownloadRestart.RangeIgnored },
        { "416", DownloadRestart.RangeRefused },
        { "other-tag", DownloadRestart.ValidatorChanged },
        { "weak-tag", DownloadRestart.ValidatorChanged },
        { "wrong-start", DownloadRestart.WrongRange },
        { "wrong-total", DownloadRestart.WrongRange },
    };

    [Theory]
    [MemberData(nameof(Restarts))]
    public async Task AResponseThatDoesNotContinueThePartialFileStartsAgainAndNeverAppendsAsync(string answer, DownloadRestart reason)
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, SyntheticApk.Bytes(100_000, seed: 77), recorded: 100_000);
        _h.Source.Then((_, _) => answer switch
        {
            "full" => FakeApkSource.Full(_h.Apk, "\"apk-2\""),
            "416" => ApkResponse.RangeNotSatisfiable(),
            "other-tag" => _h.Source.Partial(100_000, SIZE - 1, SIZE, "\"apk-2\""),
            "weak-tag" => _h.Source.Partial(100_000, SIZE - 1, SIZE, "W/" + FakeApkSource.ENTITY_TAG),
            "wrong-start" => _h.Source.Partial(90_000, SIZE - 1, SIZE),
            _ => _h.Source.Partial(100_000, SIZE - 1, SIZE + 1),
        });

        DownloadResult result = await _h.DownloadAsync(candidate);

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal(_h.Apk, _h.Store.Verified);
        Assert.Equal(("v1.2.0", reason), Assert.Single(_h.Listener.Restarts));
        Assert.Equal(new ApkRange(100_000, FakeApkSource.ENTITY_TAG), _h.Source.Requests[0]);
        Assert.All(_h.Source.Requests.Skip(1), Assert.Null);
    }

    [Fact]
    public async Task APartialFileWithNoStrongEntityTagStartsAgainWithNoRangeAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, _h.Apk.AsSpan(0, 100_000).ToArray(), recorded: 100_000, entityTag: null);

        DownloadResult result = await _h.DownloadAsync(candidate);

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal([null], _h.Source.Requests);
        Assert.Equal(("v1.2.0", DownloadRestart.NoValidator), Assert.Single(_h.Listener.Restarts));
    }

    [Fact]
    public async Task AWeakEntityTagIsNotKeptForAResumeAsync()
    {
        _h.Source.EntityTag = "W/\"apk-1\"";
        _h.Source.ThenBreakAfter(100_000);

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal([null, null], _h.Source.Requests);
        Assert.Equal(_h.Apk, _h.Store.Verified);
    }
}
