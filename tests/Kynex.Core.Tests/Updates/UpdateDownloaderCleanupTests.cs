using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>
/// AC-046, AC-053, AC-054 and UPD-F04: Kynex keeps at most one verified pending APK and removes expired, orphan, revoked,
/// obsolete and installed download files.
/// </summary>
public sealed class UpdateDownloaderCleanupTests : IDisposable
{
    private const int SIZE = DownloadHarness.SIZE;
    private readonly DownloadHarness _h = new();
    private readonly FakeMetadataSigner _signer = new();
    private readonly InstalledRelease _installed = ReleaseFixtures.Installed("1.0.0", 10);

    public void Dispose()
    {
        _h.Dispose();
    }

    [Fact]
    public async Task AReadyApkForTheFreshCandidateStaysAsync()
    {
        UpdateCandidate candidate = await ReadyAsync();

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(Fresh(candidate), _installed, CancellationToken.None);

        Assert.True(kept!.IsVerified);
        Assert.Equal(_h.Apk, _h.Store.Verified);
        Assert.Empty(_h.Listener.CleanedUp);
    }

    [Fact]
    public async Task WithNoStatusAReadyApkStaysAsync()
    {
        _ = await ReadyAsync();

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(status: null, _installed, CancellationToken.None);

        Assert.NotNull(kept);
    }

    [Theory]
    [InlineData(RevocationState.Fresh)]
    [InlineData(RevocationState.CachedOnly)]
    [InlineData(RevocationState.Stale)]
    public async Task ALedgerInAnyStateThatRevokesTheVersionRemovesThePendingApkAsync(RevocationState state)
    {
        UpdateCandidate candidate = await ReadyAsync();
        UpdateStatus status = Fresh(candidate) with
        {
            Revocation = state,
            IsCached = state != RevocationState.Fresh,
            Ledger = Ledger(new LedgerFields(2, DownloadHarness.Start) { Versions = ["1.2.0"] }),
        };

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(status, _installed, CancellationToken.None);

        Assert.Null(kept);
        _h.AssertEmpty();
        Assert.Equal(("v1.2.0", CleanupReason.Revoked), Assert.Single(_h.Listener.CleanedUp));
    }

    [Fact]
    public async Task ALedgerThatRevokesTheApkHashRemovesAPartialDownloadAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, _h.Apk.AsSpan(0, 1000).ToArray(), recorded: 1000);
        UpdateStatus status = new() { Ledger = Ledger(new LedgerFields(2, DownloadHarness.Start) { ApkSha256 = [SyntheticApk.Sha256(_h.Apk)] }) };

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(status, _installed, CancellationToken.None);

        Assert.Null(kept);
        Assert.Equal(("v1.2.0", CleanupReason.Revoked), Assert.Single(_h.Listener.CleanedUp));
    }

    [Fact]
    public async Task AFreshCheckThatOffersAnotherReleaseMakesThePendingApkObsoleteAsync()
    {
        _ = await ReadyAsync();
        UpdateCandidate newer = _h.Candidate(SyntheticApk.Bytes(2000, seed: 4), "1.3.0", 13, 4);

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(Fresh(newer), _installed, CancellationToken.None);

        Assert.Null(kept);
        Assert.Equal(("v1.2.0", CleanupReason.Obsolete), Assert.Single(_h.Listener.CleanedUp));
    }

    [Fact]
    public async Task AFreshCheckWithNoCandidateMakesThePendingApkObsoleteAsync()
    {
        UpdateCandidate candidate = await ReadyAsync();

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(Fresh(candidate) with { Candidate = null }, _installed, CancellationToken.None);

        Assert.Null(kept);
        Assert.Equal(("v1.2.0", CleanupReason.Obsolete), Assert.Single(_h.Listener.CleanedUp));
    }

    [Theory]
    [InlineData(RevocationState.CachedOnly, true)]
    [InlineData(RevocationState.Stale, false)]
    [InlineData(RevocationState.Missing, false)]
    public async Task ACheckThatIsNotFreshNeverMakesThePendingApkObsoleteAsync(RevocationState state, bool cached)
    {
        _ = await ReadyAsync();
        UpdateCandidate newer = _h.Candidate(SyntheticApk.Bytes(2000, seed: 4), "1.3.0", 13, 4);

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(Fresh(newer) with { Revocation = state, IsCached = cached }, _installed, CancellationToken.None);

        Assert.NotNull(kept);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    public async Task AnInstalledVersionCodeThatReachesThePendingApkRemovesItAsync(int installedCode)
    {
        UpdateCandidate candidate = await ReadyAsync();

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(Fresh(candidate), ReleaseFixtures.Installed("1.2.0", installedCode), CancellationToken.None);

        Assert.Null(kept);
        Assert.Equal(("v1.2.0", CleanupReason.Installed), Assert.Single(_h.Listener.CleanedUp));
    }

    [Fact]
    public async Task APartialDownloadOlderThanSevenDaysExpiresAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.SeedPartial(candidate, _h.Apk.AsSpan(0, 1000).ToArray(), recorded: 1000);
        _h.Time.Advance(TimeSpan.FromDays(7));

        Assert.NotNull(await _h.Downloader.CleanUpAsync(status: null, _installed, CancellationToken.None));

        _h.Time.Advance(TimeSpan.FromSeconds(1));
        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(status: null, _installed, CancellationToken.None);

        Assert.Null(kept);
        Assert.Equal(("v1.2.0", CleanupReason.Expired), Assert.Single(_h.Listener.CleanedUp));
    }

    [Fact]
    public async Task AReadyApkDoesNotExpireAsync()
    {
        _ = await ReadyAsync();
        _h.Time.Advance(TimeSpan.FromDays(30));

        Assert.NotNull(await _h.Downloader.CleanUpAsync(status: null, _installed, CancellationToken.None));
    }

    [Fact]
    public async Task AFileWithNoRecordIsRemovedAsync()
    {
        _h.Store.OrphanFile = true;

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(status: null, _installed, CancellationToken.None);

        Assert.Null(kept);
        Assert.False(_h.Store.OrphanFile);
        Assert.Equal((null, CleanupReason.Orphan), Assert.Single(_h.Listener.CleanedUp));
    }

    [Fact]
    public async Task AReadyRecordWithNoFileIsRemovedAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.Store.Record = DownloadRecord.Start(candidate.Manifest, DownloadHarness.Start) with { IsVerified = true, PartialBytes = SIZE };

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(status: null, _installed, CancellationToken.None);

        Assert.Null(kept);
        Assert.Equal(("v1.2.0", CleanupReason.Orphan), Assert.Single(_h.Listener.CleanedUp));
    }

    [Fact]
    public async Task APartialRecordWhosePartialFileIsGoneIsRemovedAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        _h.Store.Record = DownloadRecord.Start(candidate.Manifest, DownloadHarness.Start) with { PartialBytes = 1000 };

        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(status: null, _installed, CancellationToken.None);

        Assert.Null(kept);
        Assert.Null(_h.Store.Record);
        Assert.Equal(("v1.2.0", CleanupReason.Orphan), Assert.Single(_h.Listener.CleanedUp));
    }

    [Fact]
    public async Task NothingToRemoveReportsNothingAsync()
    {
        DownloadRecord? kept = await _h.Downloader.CleanUpAsync(status: null, _installed, CancellationToken.None);

        Assert.Null(kept);
        Assert.Empty(_h.Listener.CleanedUp);
        Assert.Equal(0, _h.Store.Deletes);
    }

    private async Task<UpdateCandidate> ReadyAsync()
    {
        UpdateCandidate candidate = _h.Candidate(_h.Apk);
        Assert.Equal(DownloadOutcome.Ready, (await _h.DownloadAsync(candidate).ConfigureAwait(false)).Outcome);
        return candidate;
    }

    private UpdateStatus Fresh(UpdateCandidate candidate)
    {
        return new UpdateStatus
        {
            Outcome = UpdateCheckOutcome.Completed,
            Candidate = candidate,
            Revocation = RevocationState.Fresh,
            Ledger = Ledger(new LedgerFields(1, DownloadHarness.Start)),
        };
    }

    private RevocationLedger Ledger(LedgerFields fields)
    {
        return RevocationLedger.Read(_signer.SignedEnvelope(fields), _signer.Trust, _signer).Value!;
    }
}
