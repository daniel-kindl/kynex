using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class DistanceTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(5_000)]
    [InlineData(1_000_000)]
    public void ADistanceFromOneMetreToOneMillionMetresIsValid(int metres)
    {
        Assert.True(Distance.TryFromMetres(metres, out Distance? distance));

        Assert.Equal(metres, distance.Metres);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1_000_001)]
    public void ADistanceOutsideOneMetreToOneMillionMetresIsInvalid(int metres)
    {
        Assert.False(Distance.TryFromMetres(metres, out Distance? distance));

        Assert.Null(distance);
    }

    [Fact]
    public void ADistanceConvertsToKilometresWithoutChangingTheStoredMetres()
    {
        Assert.True(Distance.TryFromMetres(12_500, out Distance? distance));

        Assert.Equal(12.5m, distance.Kilometres);
        Assert.Equal(12_500, distance.Metres);
    }
}
