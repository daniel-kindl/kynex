using Xunit;

namespace Kynex.App.Tests;

/// <summary>
/// Issue #72: Kynex decides before a request whether Android shows the Health Connect permission request. A request that
/// the user denies never makes Kynex open the Health Connect settings. The cases follow the permission flags that the
/// Pixel 9a showed: a deny sets "user set" (a rationale), a second deny adds "user fixed" (no rationale and no request),
/// and a closed request changes nothing.
/// </summary>
public sealed class HealthPermissionRuleTests
{
    private static readonly HealthPermissionState s_granted = new(Granted: true, Rationale: false, RationaleBefore: false);
    private static readonly HealthPermissionState s_neverRefused = new(Granted: false, Rationale: false, RationaleBefore: false);
    private static readonly HealthPermissionState s_refusedOnce = new(Granted: false, Rationale: true, RationaleBefore: false);
    private static readonly HealthPermissionState s_refusedTwice = new(Granted: false, Rationale: false, RationaleBefore: true);

    [Fact]
    public void TheFirstRequestShowsTheRequestAlthoughAndroidGivesNoRationaleYet()
    {
        Assert.True(HealthPermissionRule.ShowsRequest([s_neverRefused, s_neverRefused]));
    }

    [Fact]
    public void AfterOnlyClosedRequestsAndroidShowsTheRequestAgain()
    {
        // The device check found this: a closed request sets no flag and gives no rationale, but Android asks again.
        Assert.True(HealthPermissionRule.ShowsRequest([s_neverRefused, s_granted]));
    }

    [Fact]
    public void AfterOneRefusalAndroidShowsTheRequestAgain()
    {
        Assert.True(HealthPermissionRule.ShowsRequest([s_refusedOnce, s_refusedOnce]));
    }

    [Fact]
    public void AfterTwoRefusalsAndroidShowsNoRequest()
    {
        // A refusal gives a rationale, and the next refusal removes it (finding 2 of PR #70).
        Assert.False(HealthPermissionRule.ShowsRequest([s_refusedTwice, s_granted]));
    }

    [Fact]
    public void WithEachPermissionGrantedTheRequestAnswersAtOnce()
    {
        Assert.True(HealthPermissionRule.ShowsRequest([s_granted, s_granted]));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void OneMissingPermissionThatAndroidCanStillAskForShowsTheRequest(bool rationale, bool rationaleBefore)
    {
        Assert.True(HealthPermissionRule.ShowsRequest([s_refusedTwice, new(Granted: false, rationale, rationaleBefore)]));
    }

    [Theory]
    [InlineData(true, false, false, HealthPermissionAnswer.Granted)]
    [InlineData(false, true, false, HealthPermissionAnswer.Denied)]
    [InlineData(false, false, true, HealthPermissionAnswer.Denied)]
    [InlineData(false, false, false, HealthPermissionAnswer.NoRationale)]
    public void TheAnswerAfterARequestIsNeverNoPrompt(bool granted, bool rationale, bool rationaleBefore, HealthPermissionAnswer expected)
    {
        // After the request, a missing permission with no rationale is the result of the deny that the user just gave, when
        // it had a rationale before. With no rationale before or after, the user closed the request, or Android showed none.
        HealthPermissionState[] after = [s_granted, new(granted, rationale, rationaleBefore)];

        Assert.Equal(expected, HealthPermissionRule.AnswerAfterRequest(after));
    }

    [Theory]
    [InlineData(true, true, true, false)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, true, true)]
    [InlineData(false, false, false, false)]
    public void TheRecordKeepsEachMissingPermissionThatHadARationaleAndClearsAGrantedOne(bool granted, bool rationale, bool rationaleBefore, bool expected)
    {
        Assert.Equal(expected, HealthPermissionRule.Record(new(granted, rationale, rationaleBefore)));
    }
}
