using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

public sealed class UpdateCheckerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private readonly FakeMetadataSigner _signer = new();
    private readonly FakeReleaseSource _source;
    private readonly MemoryUpdateStateStore _store = new();
    private readonly RecordingUpdateListener _listener = new();
    private readonly ManualTimeProvider _time = new(Start);
    private readonly InstalledRelease _installed = ReleaseFixtures.Installed("1.0.0", 10);

    public UpdateCheckerTests()
    {
        _source = new FakeReleaseSource(_signer)
        {
            LiveLedger = _signer.SignedEnvelope(new LedgerFields(1, Start.AddDays(-1))),
        };
    }

    [Fact]
    public async Task WithNoPinnedKeyTheCheckSendsNoRequestAsync()
    {
        using UpdateChecker checker = new(MetadataFixtures.Unpinned, _source, _store, _signer, _time, _listener);

        UpdateStatus status = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.NotConfigured, status.Outcome);
        Assert.Null(status.Candidate);
        Assert.Equal(0, _source.ListRequests + _source.LedgerRequests + _source.AssetRequests.Count);
        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task SelectsTheNewestSafeReleaseAsync()
    {
        _source.Publish("1.1.0", 11, 2);
        _source.Publish("1.2.0", 12, 3);

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.Completed, status.Outcome);
        Assert.Equal(ReleaseVersion.Parse("1.2.0"), status.Candidate!.Manifest.Version);
        Assert.Equal(MetadataFixtures.ApkName("1.2.0"), status.Candidate.Apk.Name);
        Assert.Equal(RevocationState.Fresh, status.Revocation);
        Assert.Equal(1, status.LedgerSequence);
        Assert.False(status.InstalledRevoked);
        Assert.False(status.IsCached);
        Assert.Equal(Start.AddHours(24), status.NextScheduledCheck);
        Assert.Equal(["v1.2.0/" + ReleaseCatalog.ManifestAssetName], _source.ManifestRequests());
        Assert.Equal(3, _store.State.TrustedManifest!.Sequence);
        Assert.Equal(1, _store.State.TrustedLedgerSequence);
        Assert.Equal(Start, _store.State.LastCompletedCheck);
    }

    [Fact]
    public async Task ARevokedNewestVersionIsSkippedAndTheNewerSafeReleaseIsSelectedAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.Publish("1.3.0", 13, 4);
        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(2, Start.AddHours(-1)) { Versions = ["1.3.0"] });

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(ReleaseVersion.Parse("1.2.0"), status.Candidate!.Manifest.Version);
        Assert.Equal(["v1.2.0/" + ReleaseCatalog.ManifestAssetName], _source.ManifestRequests());
        Assert.Contains(new RejectedRelease("v1.3.0", ReleaseRejection.Revoked), _listener.Rejected);
    }

    [Fact]
    public async Task ARevokedApkHashIsSkippedAfterTheManifestIsReadAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.Publish("1.3.0", 13, 4);
        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(2, Start.AddHours(-1)) { ApkSha256 = [MetadataFixtures.ApkSha256("1.3.0")] });

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(ReleaseVersion.Parse("1.2.0"), status.Candidate!.Manifest.Version);
        Assert.Contains(new RejectedRelease("v1.3.0", ReleaseRejection.Revoked), _listener.Rejected);
        Assert.Equal(4, _store.State.TrustedManifest!.Sequence);
    }

    [Fact]
    public async Task ARevokedInstalledReleaseGivesAWarningAndANewerSafeReleaseStaysSelectableAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(2, Start.AddHours(-1)) { Versions = ["1.0.0"] });

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.True(status.InstalledRevoked);
        Assert.Equal(ReleaseVersion.Parse("1.2.0"), status.Candidate!.Manifest.Version);
    }

    [Fact]
    public async Task TheInstalledReleaseWarningStaysOfflineAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(2, Start.AddHours(-1)) { Versions = ["1.0.0"] });
        using UpdateChecker checker = Checker();
        _ = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);
        _source.ListFailure = RetryCategory.Offline;

        UpdateStatus offline = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.Failed, offline.Outcome);
        Assert.Equal(RetryCategory.Offline, offline.Failure);
        Assert.True(offline.IsCached);
        Assert.True(offline.InstalledRevoked);
        Assert.Equal(RevocationState.CachedOnly, offline.Revocation);
        Assert.Equal(ReleaseVersion.Parse("1.2.0"), offline.Candidate!.Manifest.Version);
    }

    [Fact]
    public async Task TheCandidateHasTheCleanReleaseNotesOnlineAndFromTheCacheAsync()
    {
        _source.Publish("1.2.0", 12, 3, notes: "Faster start.\r\n\u0007Fixed rest timer.");
        using UpdateChecker checker = Checker();
        UpdateStatus online = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);
        _source.ListFailure = RetryCategory.Offline;

        UpdateStatus offline = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal("Faster start.\nFixed rest timer.", online.Candidate!.Notes);
        Assert.True(offline.IsCached);
        Assert.Equal("Faster start.\nFixed rest timer.", offline.Candidate!.Notes);
    }

    [Fact]
    public async Task TheStatusHasTheEffectiveLedgerOnlineAndFromTheCacheAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(2, Start.AddHours(-1)) { Versions = ["1.1.0"] });
        using UpdateChecker checker = Checker();
        UpdateStatus online = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);
        _source.ListFailure = RetryCategory.Offline;

        UpdateStatus offline = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(2, online.Ledger!.Sequence);
        Assert.True(online.Ledger.IsRevoked(ReleaseVersion.Parse("1.1.0")!, apkSha256: null));
        Assert.Equal(2, offline.Ledger!.Sequence);
    }

    [Fact]
    public async Task WithNoAuthenticLedgerTheStatusHasNoLedgerAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.LiveLedger = [1, 2, 3];

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Null(status.Ledger);
    }

    [Fact]
    public async Task NoNewerReleaseGivesNoCandidateAsync()
    {
        _source.Publish("1.0.0", 10, 1);

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.Completed, status.Outcome);
        Assert.Null(status.Candidate);
        Assert.Empty(_source.ManifestRequests());
    }

    [Fact]
    public async Task AScheduledCheckRunsAtMostOncePerDayAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        using UpdateChecker checker = Checker();
        _ = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromHours(23));

        UpdateStatus early = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromHours(1));
        UpdateStatus due = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.NotDue, early.Outcome);
        Assert.True(early.IsCached);
        Assert.Equal(ReleaseVersion.Parse("1.2.0"), early.Candidate!.Manifest.Version);
        Assert.Equal(UpdateCheckOutcome.Completed, due.Outcome);
        Assert.Equal(2, _source.ListRequests);
    }

    [Fact]
    public async Task ACachedStatusTellsWhetherTheLastCheckFailedAsync()
    {
        using UpdateChecker checker = Checker();
        _ = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromHours(1));
        UpdateStatus afterSuccess = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromDays(1));
        _source.ListFailure = RetryCategory.Offline;
        UpdateStatus failed = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(5));
        UpdateStatus afterFailure = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.NotDue, afterSuccess.Outcome);
        Assert.False(afterSuccess.LastCheckFailed);
        Assert.Equal(UpdateCheckOutcome.Failed, failed.Outcome);
        Assert.True(failed.LastCheckFailed);
        Assert.Equal(UpdateCheckOutcome.NotDue, afterFailure.Outcome);
        Assert.True(afterFailure.LastCheckFailed);
    }

    [Fact]
    public async Task AManualCheckSkipsTheCooldownAsync()
    {
        using UpdateChecker checker = Checker();
        _ = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(5));

        UpdateStatus manual = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.Completed, manual.Outcome);
        Assert.Equal(2, _source.ListRequests);
    }

    [Theory]
    [InlineData(RetryCategory.Offline)]
    [InlineData(RetryCategory.ServerError)]
    [InlineData(RetryCategory.ClientError)]
    [InlineData(RetryCategory.InvalidResponse)]
    public async Task AFailureReturnsTheCachedStatusAndBacksOffAsync(RetryCategory failure)
    {
        _source.Publish("1.2.0", 12, 3);
        using UpdateChecker checker = Checker();
        _ = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromDays(1));
        _source.ListFailure = failure;

        UpdateStatus first = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(14));
        UpdateStatus waiting = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(1));
        UpdateStatus second = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.Failed, first.Outcome);
        Assert.Equal(failure, first.Failure);
        Assert.True(first.IsCached);
        Assert.Equal(ReleaseVersion.Parse("1.2.0"), first.Candidate!.Manifest.Version);
        Assert.Equal(Start.AddDays(1).AddMinutes(15), first.NextScheduledCheck);
        Assert.Equal(UpdateCheckOutcome.NotDue, waiting.Outcome);
        Assert.Equal(UpdateCheckOutcome.Failed, second.Outcome);
        Assert.Equal(_time.GetUtcNow().AddMinutes(30), second.NextScheduledCheck);
        Assert.Equal(2, _store.State.FailureCount);
        Assert.Equal(3, _source.ListRequests);
    }

    [Fact]
    public async Task TheBackoffStopsAtOneDayAsync()
    {
        using UpdateChecker checker = Checker();
        _source.ListFailure = RetryCategory.Offline;
        UpdateStatus status = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);
        for (int failure = 1; failure < 10; failure++)
        {
            status = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);
        }

        Assert.Equal(10, _store.State.FailureCount);
        Assert.Equal(Start.AddDays(1), status.NextScheduledCheck);
    }

    [Fact]
    public async Task TheJitterAddsUpToAQuarterOfTheDelayAsync()
    {
        using UpdateChecker checker = Checker(jitter: () => 0.999);
        _source.ListFailure = RetryCategory.Offline;

        UpdateStatus status = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);

        Assert.True(status.NextScheduledCheck > Start.AddMinutes(18.7));
        Assert.True(status.NextScheduledCheck < Start.AddMinutes(18.75));
    }

    [Fact]
    public async Task ARateLimitWaitsForRetryAfterAlsoForAManualCheckAsync()
    {
        using UpdateChecker checker = Checker();
        _source.ListFailure = RetryCategory.RateLimited;
        _source.RetryAfter = TimeSpan.FromMinutes(10);

        UpdateStatus limited = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);
        _source.ListFailure = RetryCategory.None;
        _time.Advance(TimeSpan.FromMinutes(9));
        UpdateStatus manual = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(1));
        UpdateStatus after = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.Failed, limited.Outcome);
        Assert.Equal(RetryCategory.RateLimited, limited.Failure);
        Assert.True(limited.LastCheckFailed);
        Assert.Equal(Start.AddMinutes(10), limited.NextScheduledCheck);
        Assert.Equal(UpdateCheckOutcome.RateLimited, manual.Outcome);
        Assert.True(manual.LastCheckFailed);
        Assert.Equal(UpdateCheckOutcome.Completed, after.Outcome);
        Assert.False(after.LastCheckFailed);
        Assert.Equal(2, _source.ListRequests);
    }

    [Fact]
    public async Task ARateLimitWithNoRetryAfterWaitsAtLeastOneMinuteAsync()
    {
        _source.ListFailure = RetryCategory.RateLimited;

        UpdateStatus limited = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(Start.AddMinutes(1), limited.NextScheduledCheck);
    }

    [Fact]
    public async Task AShortRetryAfterStillWaitsOneMinuteAsync()
    {
        _source.ListFailure = RetryCategory.RateLimited;
        _source.RetryAfter = TimeSpan.FromSeconds(10);

        UpdateStatus limited = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(Start.AddMinutes(1), limited.NextScheduledCheck);
    }

    [Fact]
    public async Task AFailedReleaseLedgerReadFailsTheCheckAsync()
    {
        _source.LiveLedger = null;
        _source.Publish("1.0.0", 10, 1);
        _source.AssetFailure = RetryCategory.ServerError;

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.Failed, status.Outcome);
        Assert.Equal(RetryCategory.ServerError, status.Failure);
    }

    [Fact]
    public async Task ARateLimitOnTheLedgerAlsoStopsTheCheckAsync()
    {
        _source.LedgerFailure = RetryCategory.RateLimited;
        _source.RetryAfter = TimeSpan.FromMinutes(5);

        UpdateStatus limited = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(RetryCategory.RateLimited, limited.Failure);
        Assert.Equal(Start.AddMinutes(5), _store.State.RateLimitedUntil);
    }

    [Fact]
    public async Task ATransientManifestFailureFailsTheCheckAndDoesNotSelectAnOlderReleaseAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.Publish("1.3.0", 13, 4);
        _source.AssetFailure = RetryCategory.ServerError;

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.Failed, status.Outcome);
        Assert.Equal(RetryCategory.ServerError, status.Failure);
        Assert.Null(status.Candidate);
        Assert.Equal(1, _store.State.FailureCount);
    }

    [Fact]
    public async Task AnUnchangedReleaseListUsesTheConditionalCacheAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        using UpdateChecker checker = Checker();
        _ = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        UpdateStatus second = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(1, _source.ListNotModified);
        Assert.Equal(1, _source.LedgerNotModified);
        Assert.Equal(ReleaseVersion.Parse("1.2.0"), second.Candidate!.Manifest.Version);
        Assert.Equal(RevocationState.Fresh, second.Revocation);
    }

    [Fact]
    public async Task WithNoLiveLedgerTheLedgerOfTheNewestReleaseIsUsedAsync()
    {
        _source.LiveLedger = null;
        _source.Publish("1.1.0", 11, 2, new LedgerFields(1, Start.AddDays(-10)));
        _source.Publish("1.2.0", 12, 3, new LedgerFields(2, Start.AddDays(-2)));

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(RevocationState.Fresh, status.Revocation);
        Assert.Equal(2, status.LedgerSequence);
        Assert.Contains("v1.2.0/" + ReleaseCatalog.LedgerAssetName, _source.AssetRequests, StringComparer.Ordinal);
        Assert.DoesNotContain("v1.1.0/" + ReleaseCatalog.LedgerAssetName, _source.AssetRequests, StringComparer.Ordinal);
        Assert.Equal([new LedgerObservation(LedgerSource.Release, LedgerOutcome.Accepted, 2, Rejection: null)], _listener.Ledgers);
    }

    [Fact]
    public async Task AFreshLiveLedgerRevokesAPublishedReleaseWithNoChangeToItsAssetsAsync()
    {
        _source.LiveLedger = null;
        _source.Publish("1.2.0", 12, 3, new LedgerFields(1, Start.AddDays(-2)));
        using UpdateChecker checker = Checker();
        UpdateStatus before = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);
        _time.Advance(TimeSpan.FromDays(1));

        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(2, _time.GetUtcNow()) { Versions = ["1.2.0"] });
        UpdateStatus after = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.NotNull(before.Candidate);
        Assert.Null(after.Candidate);
        Assert.Equal(RevocationState.Fresh, after.Revocation);
        Assert.Equal(2, after.LedgerSequence);
        Assert.Contains(new RejectedRelease("v1.2.0", ReleaseRejection.Revoked), _listener.Rejected);
    }

    [Fact]
    public async Task AReplayedLiveLedgerFailsClosedAndOffersNoReleaseAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(5, Start.AddDays(-1)));
        using UpdateChecker checker = Checker();
        _ = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(4, Start));
        UpdateStatus replayed = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(RevocationState.Rejected, replayed.Revocation);
        Assert.Null(replayed.Candidate);
        Assert.Equal(5, replayed.LedgerSequence);
        Assert.Equal(5, _store.State.TrustedLedgerSequence);
        Assert.Null(_store.State.Candidate);
    }

    [Fact]
    public async Task TheTrustedSequencesSurviveANewCheckerAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(5, Start.AddDays(-1)));
        _ = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(4, Start));
        UpdateStatus replayed = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(RevocationState.Rejected, replayed.Revocation);
    }

    [Fact]
    public async Task WithNoAuthenticLedgerNoReleaseIsOfferedAsync()
    {
        _source.LiveLedger = null;
        _source.Publish("1.2.0", 12, 3);
        _source.RemoveAsset("v1.2.0", ReleaseCatalog.LedgerAssetName);

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.Completed, status.Outcome);
        Assert.Equal(RevocationState.Missing, status.Revocation);
        Assert.Null(status.Candidate);
        Assert.Null(_store.State.Candidate);
    }

    [Fact]
    public async Task ARevokedInstalledApkHashGivesAWarningOnlineAndOfflineAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(2, Start.AddHours(-1)) { ApkSha256 = [MetadataFixtures.ApkSha256("1.0.0")] });
        InstalledRelease installed = _installed with { ApkSha256 = MetadataFixtures.ApkSha256("1.0.0") };
        using UpdateChecker checker = Checker();

        UpdateStatus online = await checker.CheckAsync(UpdateCheckTrigger.Manual, installed, CancellationToken.None);
        _source.ListFailure = RetryCategory.Offline;
        UpdateStatus offline = await checker.CheckAsync(UpdateCheckTrigger.Manual, installed, CancellationToken.None);

        Assert.True(online.InstalledRevoked);
        Assert.True(offline.InstalledRevoked);
        Assert.Equal(ReleaseVersion.Parse("1.2.0"), online.Candidate!.Manifest.Version);
    }

    [Fact]
    public async Task AStaleLedgerStillOffersTheReleaseButIsNotFreshAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.LiveLedger = _signer.SignedEnvelope(new LedgerFields(1, Start.AddDays(-40)));

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(RevocationState.Stale, status.Revocation);
        Assert.NotNull(status.Candidate);
    }

    [Fact]
    public async Task AnInvalidLiveLedgerFailsClosedAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.LiveLedger = new FakeMetadataSigner(seed: 7).SignedEnvelope(new LedgerFields(1, Start));

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(RevocationState.Rejected, status.Revocation);
        Assert.Null(status.Candidate);
        Assert.Equal([new LedgerObservation(LedgerSource.Live, LedgerOutcome.Invalid, Sequence: null, ReleaseRejection.InvalidSignature)], _listener.Ledgers);
    }

    [Fact]
    public async Task ATamperedManifestIsRejectedAndTheOlderSafeReleaseIsSelectedAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _source.Publish("1.3.0", 13, 4, change: fields => fields with { ApplicationId = "dev.danielkindl.kynex.smoke" });

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(ReleaseVersion.Parse("1.2.0"), status.Candidate!.Manifest.Version);
        Assert.Contains(new RejectedRelease("v1.3.0", ReleaseRejection.ForeignApplication), _listener.Rejected);
    }

    [Fact]
    public async Task ReportsIgnoredReleasesAsync()
    {
        _source.Add(ReleaseFixtures.Complete("2.0.0") with { IsDraft = true });
        _source.Publish("1.2.0", 12, 3);

        _ = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Contains(new RejectedRelease("v2.0.0", ReleaseRejection.NotStable), _listener.Rejected);
        UpdateStatus finished = Assert.Single(_listener.Finished).Status;
        Assert.Equal(UpdateCheckOutcome.Completed, finished.Outcome);
    }

    [Fact]
    public async Task ReadsAtMostFiveManifestsInOneCheckAsync()
    {
        for (int minor = 1; minor <= 8; minor++)
        {
            _source.Publish("1." + minor.ToString(CultureInfo.InvariantCulture) + ".0", 10 + minor, minor, change: fields => fields with { Repository = "someone/kynex" });
        }

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Null(status.Candidate);
        Assert.Equal(5, _source.ManifestRequests().Count);
    }

    [Fact]
    public async Task AStoreThatCannotLoadOffersNothingAndSendsNoRequestAsync()
    {
        _store.FailLoad = true;

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.StoreFailed, status.Outcome);
        Assert.Null(status.Candidate);
        Assert.Equal(0, _source.ListRequests);
        Assert.Equal(["load"], _listener.StoreFailures);
    }

    [Fact]
    public async Task AStoreThatCannotSaveOffersNothingAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        _store.FailSave = true;

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.StoreFailed, status.Outcome);
        Assert.Null(status.Candidate);
        Assert.Equal(["save"], _listener.StoreFailures);
    }

    [Fact]
    public async Task ACachedCandidateThatIsNoLongerNewerIsNotShownAsync()
    {
        _source.Publish("1.2.0", 12, 3);
        using UpdateChecker checker = Checker();
        _ = await checker.CheckAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        UpdateStatus afterUpdate = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, ReleaseFixtures.Installed("1.2.0", 12), CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.NotDue, afterUpdate.Outcome);
        Assert.Null(afterUpdate.Candidate);
    }

    [Fact]
    public async Task EachFinishedCheckIsReportedOnceAsync()
    {
        using UpdateChecker checker = Checker();

        _ = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);
        _ = await checker.CheckAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);

        Assert.Equal([UpdateCheckOutcome.Completed, UpdateCheckOutcome.NotDue], _listener.Finished.Select(entry => entry.Status.Outcome));
    }

    private async Task<UpdateStatus> CheckOnceAsync(UpdateCheckTrigger trigger, InstalledRelease installed, CancellationToken cancellationToken)
    {
        using UpdateChecker checker = Checker();
        return await checker.CheckAsync(trigger, installed, cancellationToken).ConfigureAwait(false);
    }

    private UpdateChecker Checker(Func<double>? jitter = null)
    {
        return new UpdateChecker(_signer.Trust, _source, _store, _signer, _time, _listener, jitter ?? (() => 0));
    }
}
