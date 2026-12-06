using System;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

public sealed class RevocationTrackerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private readonly FakeMetadataSigner _signer = new();

    [Fact]
    public void WithNoLedgerTheStateIsMissing()
    {
        RevocationTracker tracker = Tracker(trusted: null);

        Assert.Equal(RevocationState.Missing, tracker.State);
        Assert.Null(tracker.Effective);
    }

    [Fact]
    public void ACachedLedgerIsNeverFresh()
    {
        RevocationTracker tracker = Tracker(Ledger(new LedgerFields(3, Now.AddHours(-1)) { Versions = ["1.0.0"] }));

        Assert.Equal(RevocationState.CachedOnly, tracker.State);
        Assert.True(tracker.Effective!.IsRevoked(ReleaseVersion.Parse("1.0.0")!, apkSha256: null));
    }

    [Fact]
    public void AnOnlineLedgerWithAHigherSequenceIsAcceptedAndFresh()
    {
        RevocationTracker tracker = Tracker(Ledger(new LedgerFields(3, Now.AddDays(-2))));

        LedgerObservation observation = tracker.Observe(LedgerSource.Live, _signer.SignedEnvelope(new LedgerFields(4, Now.AddDays(-1)) { Versions = ["1.1.0"] }));

        Assert.Equal(new LedgerObservation(LedgerSource.Live, LedgerOutcome.Accepted, 4, Rejection: null), observation);
        Assert.Equal(4, tracker.Effective!.Sequence);
        Assert.Equal(RevocationState.Fresh, tracker.State);
    }

    [Fact]
    public void TheSameLedgerOnlineConfirmsTheCachedLedger()
    {
        byte[] envelope = _signer.SignedEnvelope(new LedgerFields(3, Now.AddDays(-2)));
        RevocationTracker tracker = Tracker(RevocationLedger.Read(envelope, _signer.Trust, _signer).Value);

        LedgerObservation observation = tracker.Observe(LedgerSource.Live, envelope);

        Assert.Equal(LedgerOutcome.Unchanged, observation.Outcome);
        Assert.Equal(RevocationState.Fresh, tracker.State);
    }

    [Fact]
    public void ALedgerWithALowerSequenceIsAReplayAndFailsClosed()
    {
        RevocationTracker tracker = Tracker(Ledger(new LedgerFields(5, Now.AddDays(-1)) { Versions = ["1.1.0"] }));

        LedgerObservation observation = tracker.Observe(LedgerSource.Live, _signer.SignedEnvelope(new LedgerFields(4, Now)));

        Assert.Equal(LedgerOutcome.Replayed, observation.Outcome);
        Assert.Equal(5, tracker.Effective!.Sequence);
        Assert.True(tracker.Effective.IsRevoked(ReleaseVersion.Parse("1.1.0")!, apkSha256: null));
        Assert.Equal(RevocationState.Rejected, tracker.State);
    }

    [Fact]
    public void OtherBytesWithTheSameSequenceAreAConflictAndFailClosed()
    {
        RevocationTracker tracker = Tracker(Ledger(new LedgerFields(5, Now.AddDays(-1))));

        LedgerObservation observation = tracker.Observe(LedgerSource.Live, _signer.SignedEnvelope(new LedgerFields(5, Now) { Versions = ["1.1.0"] }));

        Assert.Equal(LedgerOutcome.Conflicting, observation.Outcome);
        Assert.Equal(RevocationState.Rejected, tracker.State);
    }

    [Fact]
    public void AnInvalidOnlineLedgerFailsClosedAndKeepsTheCachedRevocations()
    {
        RevocationTracker tracker = Tracker(Ledger(new LedgerFields(5, Now.AddDays(-1)) { Versions = ["1.1.0"] }));

        LedgerObservation observation = tracker.Observe(LedgerSource.Live, new FakeMetadataSigner(seed: 9).SignedEnvelope(new LedgerFields(6, Now)));

        Assert.Equal(new LedgerObservation(LedgerSource.Live, LedgerOutcome.Invalid, Sequence: null, ReleaseRejection.InvalidSignature), observation);
        Assert.Equal(5, tracker.Effective!.Sequence);
        Assert.Equal(RevocationState.Rejected, tracker.State);
    }

    [Fact]
    public void AnOnlineLedgerOlderThanTheWindowIsStaleButItsRevocationsApply()
    {
        RevocationTracker tracker = Tracker(trusted: null);

        _ = tracker.Observe(LedgerSource.Release, _signer.SignedEnvelope(new LedgerFields(2, Now - TimeSpan.FromDays(30) - TimeSpan.FromSeconds(1)) { Versions = ["1.1.0"] }));

        Assert.Equal(RevocationState.Stale, tracker.State);
        Assert.True(tracker.Effective!.IsRevoked(ReleaseVersion.Parse("1.1.0")!, apkSha256: null));
    }

    [Fact]
    public void AnOnlineLedgerAtTheEndOfTheWindowIsFresh()
    {
        RevocationTracker tracker = Tracker(trusted: null);

        _ = tracker.Observe(LedgerSource.Live, _signer.SignedEnvelope(new LedgerFields(2, Now - TimeSpan.FromDays(30))));

        Assert.Equal(RevocationState.Fresh, tracker.State);
    }

    [Fact]
    public void ALedgerFromMoreThanOneDayInTheFutureIsStale()
    {
        RevocationTracker early = Tracker(trusted: null);
        RevocationTracker skewed = Tracker(trusted: null);

        _ = early.Observe(LedgerSource.Live, _signer.SignedEnvelope(new LedgerFields(2, Now + TimeSpan.FromDays(1) + TimeSpan.FromSeconds(1))));
        _ = skewed.Observe(LedgerSource.Live, _signer.SignedEnvelope(new LedgerFields(2, Now + TimeSpan.FromHours(23))));

        Assert.Equal(RevocationState.Stale, early.State);
        Assert.Equal(RevocationState.Fresh, skewed.State);
    }

    private RevocationTracker Tracker(RevocationLedger? trusted)
    {
        return new RevocationTracker(trusted, _signer.Trust, _signer, Now);
    }

    private RevocationLedger Ledger(LedgerFields fields)
    {
        return RevocationLedger.Read(_signer.SignedEnvelope(fields), _signer.Trust, _signer).Value!;
    }
}
