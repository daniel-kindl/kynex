using Xunit;

namespace Kynex.App.Tests;

/// <summary>
/// Issue #72: Kynex decides before a request whether Android shows the Health Connect permission request. A request that
/// the user denies never makes Kynex open the Health Connect settings.
/// </summary>
public sealed class HealthPermissionRuleTests
{
    private static readonly HealthPermissionState s_granted = new(Granted: true, Rationale: false);
    private static readonly HealthPermissionState s_refusedOnce = new(Granted: false, Rationale: true);
    private static readonly HealthPermissionState s_missingWithNoRationale = new(Granted: false, Rationale: false);

    [Fact]
    public void TheFirstRequestShowsTheRequestAlthoughAndroidGivesNoRationaleYet()
    {
        Assert.True(HealthPermissionRule.ShowsRequest(askedBefore: false, [s_missingWithNoRationale, s_missingWithNoRationale]));
    }

    [Fact]
    public void AfterOneRefusalAndroidShowsTheRequestAgain()
    {
        Assert.True(HealthPermissionRule.ShowsRequest(askedBefore: true, [s_refusedOnce, s_refusedOnce]));
    }

    [Fact]
    public void AfterTwoRefusalsAndroidShowsNoRequest()
    {
        // A closed request and a Don't allow are two refusals. Android then gives no rationale (finding 2 of PR #70).
        Assert.False(HealthPermissionRule.ShowsRequest(askedBefore: true, [s_missingWithNoRationale, s_granted]));
    }

    [Fact]
    public void WithEachPermissionGrantedTheRequestAnswersAtOnce()
    {
        Assert.True(HealthPermissionRule.ShowsRequest(askedBefore: true, [s_granted, s_granted]));
    }

    [Fact]
    public void OneMissingPermissionThatAndroidCanStillAskForShowsTheRequest()
    {
        Assert.True(HealthPermissionRule.ShowsRequest(askedBefore: true, [s_missingWithNoRationale, s_refusedOnce]));
    }

    [Theory]
    [InlineData(true, true, HealthPermissionAnswer.Granted)]
    [InlineData(true, false, HealthPermissionAnswer.Denied)]
    [InlineData(false, false, HealthPermissionAnswer.Denied)]
    public void TheAnswerAfterARequestIsNeverNoPrompt(bool first, bool second, HealthPermissionAnswer expected)
    {
        // After the request, a missing permission with no rationale is the result of the deny that the user just gave.
        Assert.Equal(expected, HealthPermissionRule.AnswerAfterRequest([new(first, Rationale: false), new(second, Rationale: false)]));
    }
}
