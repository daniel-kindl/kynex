using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class HeartRateBpmTests
{
    [Theory]
    [InlineData(20)]
    [InlineData(145)]
    [InlineData(300)]
    public void AHeartRateFromTwentyToThreeHundredIsValid(int beatsPerMinute)
    {
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(beatsPerMinute, out HeartRateBpm? heartRate));

        Assert.Equal(beatsPerMinute, heartRate.BeatsPerMinute);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(19)]
    [InlineData(301)]
    [InlineData(-60)]
    public void AHeartRateOutsideTwentyToThreeHundredIsInvalid(int beatsPerMinute)
    {
        Assert.False(HeartRateBpm.TryFromBeatsPerMinute(beatsPerMinute, out HeartRateBpm? heartRate));

        Assert.Null(heartRate);
    }
}
