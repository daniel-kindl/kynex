using System;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class DurationTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(90)]
    [InlineData(86_400)]
    public void ADurationFromOneSecondToTwentyFourHoursIsValid(int seconds)
    {
        Assert.True(Duration.TryFromSeconds(seconds, out Duration? duration));

        Assert.Equal(seconds, duration.Seconds);
        Assert.Equal(TimeSpan.FromSeconds(seconds), duration.ToTimeSpan());
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(86_401)]
    public void ADurationOutsideOneSecondToTwentyFourHoursIsInvalid(int seconds)
    {
        Assert.False(Duration.TryFromSeconds(seconds, out Duration? duration));

        Assert.Null(duration);
    }
}
