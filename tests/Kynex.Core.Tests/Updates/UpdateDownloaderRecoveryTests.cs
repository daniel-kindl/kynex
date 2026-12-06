using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>AC-046, AC-054 and UPD-F01: bounded retries, storage checks, cancellation and the removal of old download files.</summary>
public sealed class UpdateDownloaderRecoveryTests : IDisposable
{
    private const int SIZE = DownloadHarness.SIZE;
    private static readonly DateTimeOffset Start = DownloadHarness.Start;
    private readonly DownloadHarness _h = new();

    public void Dispose()
    {
        _h.Dispose();
    }

    [Theory]
    [InlineData(RetryCategory.Offline)]
    [InlineData(RetryCategory.ServerError)]
    [InlineData(RetryCategory.RateLimited)]
    public async Task ATransientFailureRetriesWithExponentialBackoffAsync(RetryCategory failure)
    {
        _h.Source.ThenFail(failure);
        _h.Source.ThenFail(failure);

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)], _h.Delays);
        Assert.Equal([1, 2], _h.Listener.Retries.Select(retry => retry.Attempt));
        Assert.All(_h.Listener.Retries, retry => Assert.Equal(failure, retry.Category));
    }

    [Fact]
    public async Task TheJitterShortensTheDelayToHalfAtMostAsync()
    {
        using UpdateDownloader downloader = _h.CreateDownloader(jitter: 0);
        _h.Source.ThenFail(RetryCategory.ServerError);

        _ = await downloader.DownloadAsync(_h.Candidate(_h.Apk), progress: null, CancellationToken.None);

        Assert.Equal([TimeSpan.FromSeconds(1)], _h.Delays);
    }

    [Fact]
    public async Task AfterFiveFailedAttemptsTheRunStopsAndKeepsThePartialFileAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, _h.Apk.AsSpan(0, 100_000).ToArray(), recorded: 100_000);
        for (int attempt = 0; attempt < 6; attempt++)
        {
            _h.Source.ThenFail(RetryCategory.ServerError);
        }

        DownloadResult result = await _h.DownloadAsync(candidate);

        Assert.Equal(new DownloadResult(DownloadOutcome.Failed, DownloadFailure.ServerError, 100_000), result);
        Assert.Equal(UpdateDownloader.MaxAttempts, _h.Source.Requests.Count);
        Assert.Equal(UpdateDownloader.MaxAttempts - 1, _h.Delays.Count);
        Assert.Equal(100_000, _h.Store.Partial.Length);
        Assert.Empty(_h.Listener.CleanedUp);
    }

    [Fact]
    public async Task TheDelaysDoubleAndStayUnderTheCapAsync()
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            _h.Source.ThenFail(RetryCategory.Offline);
        }

        using UpdateDownloader downloader = _h.CreateDownloader();
        _ = await downloader.DownloadAsync(_h.Candidate(_h.Apk), progress: null, CancellationToken.None);

        Assert.Equal([2, 4, 8, 16], _h.Delays.Select(delay => delay.TotalSeconds));
        Assert.All(_h.Delays, delay => Assert.True(delay <= UpdateDownloader.MaxDelay));
    }

    [Fact]
    public async Task RetryAfterSetsTheDelayAsync()
    {
        _h.Source.ThenFail(RetryCategory.RateLimited, TimeSpan.FromSeconds(30));

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal([TimeSpan.FromSeconds(30)], _h.Delays);
    }

    [Fact]
    public async Task ARetryAfterLongerThanTheLimitStopsTheRunWithNoWaitAsync()
    {
        _h.Source.ThenFail(RetryCategory.RateLimited, TimeSpan.FromMinutes(20));

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadFailure.RateLimited, result.Failure);
        Assert.Empty(_h.Delays);
        _ = Assert.Single(_h.Source.Requests);
    }

    [Theory]
    [InlineData(RetryCategory.ClientError, DownloadFailure.ClientError)]
    [InlineData(RetryCategory.InvalidResponse, DownloadFailure.InvalidResponse)]
    public async Task APermanentFailureDoesNotRetryAndRemovesThePartialFileAsync(RetryCategory failure, DownloadFailure expected)
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, _h.Apk.AsSpan(0, 100_000).ToArray(), recorded: 100_000);
        _h.Source.ThenFail(failure);

        DownloadResult result = await _h.DownloadAsync(candidate);

        Assert.Equal(expected, result.Failure);
        _ = Assert.Single(_h.Source.Requests);
        Assert.Empty(_h.Delays);
        _h.AssertEmpty();
        Assert.Contains(("v1.2.0", CleanupReason.Failed), _h.Listener.CleanedUp);
    }

    [Fact]
    public async Task APartialResponseToARequestWithNoRangeIsInvalidAsync()
    {
        _h.Source.Then((_, _) => _h.Source.Partial(0, SIZE - 1, SIZE));

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadFailure.InvalidResponse, result.Failure);
        _h.AssertEmpty();
    }

    [Fact]
    public async Task TooLittleFreeSpaceSendsNoRequestAndKeepsThePartialFileAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, _h.Apk.AsSpan(0, 100_000).ToArray(), recorded: 100_000);
        _h.Store.FreeBytes = SIZE - 100_000 + UpdateDownloader.ReserveBytes - 1;

        DownloadResult result = await _h.DownloadAsync(candidate);

        Assert.Equal(new DownloadResult(DownloadOutcome.Failed, DownloadFailure.LowStorage, 100_000), result);
        Assert.Empty(_h.Source.Requests);
        Assert.Equal(100_000, _h.Store.Partial.Length);
    }

    [Fact]
    public async Task EnoughFreeSpaceForTheRestStartsTheDownloadAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, _h.Apk.AsSpan(0, 100_000).ToArray(), recorded: 100_000);
        _h.Store.FreeBytes = SIZE - 100_000 + UpdateDownloader.ReserveBytes;

        DownloadResult result = await _h.DownloadAsync(candidate);

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
    }

    [Fact]
    public async Task AWriteFailureRemovesThePartialFileAsync()
    {
        _h.Store.FailWrites = true;

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadFailure.StorageFailed, result.Failure);
        _h.AssertEmpty();
        Assert.Contains(("v1.2.0", CleanupReason.Failed), _h.Listener.CleanedUp);
    }

    [Fact]
    public async Task ARecordThatCannotBeSavedFailsTheRunAsync()
    {
        _h.Store.FailRecordSave = true;

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadFailure.StorageFailed, result.Failure);
        Assert.Empty(_h.Source.Requests);
    }

    [Fact]
    public async Task ACancelByTheUserRemovesThePartialFileAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, _h.Apk.AsSpan(0, 100_000).ToArray(), recorded: 100_000);

        Assert.True(await _h.Downloader.DiscardAsync(CleanupReason.Cancelled, CancellationToken.None));

        _h.AssertEmpty();
        Assert.Equal(("v1.2.0", CleanupReason.Cancelled), Assert.Single(_h.Listener.CleanedUp));
    }

    [Fact]
    public async Task AReadyApkForTheSameReleaseSendsNoRequestAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _ = await _h.DownloadAsync(candidate);
        _h.Source.Requests.Clear();

        DownloadResult again = await _h.DownloadAsync(candidate);

        Assert.Equal(new DownloadResult(DownloadOutcome.Ready, DownloadFailure.None, SIZE), again);
        Assert.Empty(_h.Source.Requests);
    }

    [Fact]
    public async Task ARecordOfAnotherReleaseIsRemovedBeforeTheDownloadAsync()
    {
        byte[] older = SyntheticApk.Bytes(1000, seed: 3);
        _h.Store.Record = DownloadRecord.Start(_h.Candidate(older, "1.1.0", 11, 2).Manifest, Start) with { IsVerified = true };
        _h.Store.SeedVerified(older);

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal(_h.Apk, _h.Store.Verified);
        Assert.Equal(("v1.1.0", CleanupReason.Obsolete), _h.Listener.CleanedUp[0]);
    }

    [Fact]
    public async Task FilesWithNoRecordAreRemovedBeforeTheDownloadAsync()
    {
        _h.Store.OrphanFile = true;

        DownloadResult result = await _h.DownloadAsync(_h.Candidate(_h.Apk));

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal((null, CleanupReason.Orphan), _h.Listener.CleanedUp[0]);
    }

    [Fact]
    public async Task AnExpiredPartialFileStartsAgainWithNoRangeAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, _h.Apk.AsSpan(0, 100_000).ToArray(), recorded: 100_000);
        _h.Time.Advance(UpdateDownloader.PartialTimeToLive + TimeSpan.FromSeconds(1));

        DownloadResult result = await _h.DownloadAsync(candidate);

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal([null], _h.Source.Requests);
        Assert.Equal(("v1.2.0", CleanupReason.Expired), _h.Listener.CleanedUp[0]);
        Assert.Equal(_h.Time.GetUtcNow(), _h.Store.Record!.StartedAt);
    }

    [Fact]
    public async Task AVerifiedRecordWithNoFileStartsAgainAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.Store.Record = DownloadRecord.Start(candidate.Manifest, Start) with { IsVerified = true, PartialBytes = SIZE };

        DownloadResult result = await _h.DownloadAsync(candidate);

        Assert.Equal(DownloadOutcome.Ready, result.Outcome);
        Assert.Equal([null], _h.Source.Requests);
        Assert.Equal(("v1.2.0", CleanupReason.Orphan), _h.Listener.CleanedUp[0]);
    }

}
