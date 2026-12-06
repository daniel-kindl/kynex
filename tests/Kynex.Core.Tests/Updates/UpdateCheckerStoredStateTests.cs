using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>The update check with a stored state that it must not trust as it is: a long wait, a moved clock or a ledger that does not verify.</summary>
public sealed class UpdateCheckerStoredStateTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private readonly FakeMetadataSigner _signer = new();
    private readonly FakeReleaseSource _source;
    private readonly MemoryUpdateStateStore _store = new();
    private readonly ManualTimeProvider _time = new(Start);
    private readonly InstalledRelease _installed = ReleaseFixtures.Installed("1.0.0", 10);

    public UpdateCheckerStoredStateTests()
    {
        _source = new FakeReleaseSource(_signer);
    }

    [Fact]
    public async Task ALongRetryAfterWaitsAtMostOneDayAsync()
    {
        _source.ListFailure = RetryCategory.RateLimited;
        _source.RetryAfter = TimeSpan.FromDays(3);

        UpdateStatus limited = await CheckOnceAsync(UpdateCheckTrigger.Manual, _installed, CancellationToken.None);

        Assert.Equal(Start.AddDays(1), limited.NextScheduledCheck);
        Assert.Equal(Start.AddDays(1), _store.State.RateLimitedUntil);
    }

    [Theory]
    [InlineData("rate")]
    [InlineData("attempt")]
    [InlineData("completed")]
    public async Task AStoredInstantFarInTheFutureDoesNotBlockChecksAsync(string field)
    {
        DateTimeOffset future = Start.AddDays(5);
        _store.State = field switch
        {
            "rate" => UpdateState.Empty with { RateLimitedUntil = future },
            "attempt" => UpdateState.Empty with { NextAttemptAt = future, FailureCount = 3 },
            _ => UpdateState.Empty with { LastCompletedCheck = future },
        };

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.Completed, status.Outcome);
        Assert.Equal(1, _source.ListRequests);
    }

    [Fact]
    public async Task AStoredLedgerThatDoesNotVerifyIsNotUsedAsync()
    {
        _store.State = UpdateState.Empty with
        {
            TrustedLedger = new FakeMetadataSigner(seed: 7).SignedEnvelope(new LedgerFields(3, Start) { Versions = ["1.0.0"] }),
            TrustedLedgerSequence = 3,
            Candidate = new CachedCandidate(MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 3)), _signer.Sign(MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 3)))),
            LastCompletedCheck = Start,
        };

        UpdateStatus status = await CheckOnceAsync(UpdateCheckTrigger.Scheduled, _installed, CancellationToken.None);

        Assert.Equal(UpdateCheckOutcome.NotDue, status.Outcome);
        Assert.Equal(RevocationState.Missing, status.Revocation);
        Assert.Null(status.LedgerSequence);
        Assert.False(status.InstalledRevoked);
        Assert.Null(status.Candidate);
    }

    private async Task<UpdateStatus> CheckOnceAsync(UpdateCheckTrigger trigger, InstalledRelease installed, CancellationToken cancellationToken)
    {
        using UpdateChecker checker = new(_signer.Trust, _source, _store, _signer, _time, new RecordingUpdateListener(), () => 0);
        return await checker.CheckAsync(trigger, installed, cancellationToken).ConfigureAwait(false);
    }
}
