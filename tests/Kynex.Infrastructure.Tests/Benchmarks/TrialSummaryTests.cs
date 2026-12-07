using System;
using System.Linq;
using Kynex.Infrastructure.Benchmarks;
using Xunit;

namespace Kynex.Infrastructure.Tests.Benchmarks;

/// <summary>The PERF-001 statistics (AC-039): nearest-rank p95, with each failed or timed-out trial counted as a failure.</summary>
public sealed class TrialSummaryTests
{
    private static readonly TimeSpan?[] Twenty = [.. Enumerable.Range(1, 20).Select(static ms => (TimeSpan?)TimeSpan.FromMilliseconds(ms))];

    [Fact]
    public void ThePercentilesUseTheNearestRank()
    {
        TrialSummary summary = TrialSummary.From(Twenty);

        Assert.Equal(20, summary.Count);
        Assert.Equal(0, summary.Failures);
        Assert.Equal(TimeSpan.FromMilliseconds(10), summary.Median);
        Assert.Equal(TimeSpan.FromMilliseconds(19), summary.P95);
    }

    [Fact]
    public void AFailedTrialIsTheSlowestSampleAndIsNotDiscarded()
    {
        TimeSpan?[] trials = [.. Twenty[..19], null];

        TrialSummary summary = TrialSummary.From(trials);

        Assert.Equal(20, summary.Count);
        Assert.Equal(1, summary.Failures);
        Assert.Equal(TimeSpan.FromMilliseconds(19), summary.P95);
    }

    [Fact]
    public void AP95ThatFallsOnAFailureHasNoTimeAndFails()
    {
        TimeSpan?[] trials = [.. Twenty[..18], null, null];

        TrialSummary summary = TrialSummary.From(trials);

        Assert.Null(summary.P95);
        Assert.False(summary.Meets(TimeSpan.FromHours(1)));
    }

    [Theory]
    [InlineData(19, true)]
    [InlineData(18, false)]
    public void TheLimitIsInclusive(int limitMilliseconds, bool meets)
    {
        Assert.Equal(meets, TrialSummary.From(Twenty).Meets(TimeSpan.FromMilliseconds(limitMilliseconds)));
    }

    [Fact]
    public void NoTrialsMeetNoLimit()
    {
        TrialSummary summary = TrialSummary.From([]);

        Assert.Null(summary.P95);
        Assert.False(summary.Meets(TimeSpan.MaxValue));
    }
}
