using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class ResistanceTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    [InlineData(1000)]
    public void AResistanceLevelFromOneToOneThousandIsValid(int level)
    {
        Assert.True(Resistance.TryFromLevel(level, out Resistance? resistance));

        Assert.Equal(level, resistance.Level);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(1001)]
    public void AResistanceLevelOutsideOneToOneThousandIsInvalid(int level)
    {
        Assert.False(Resistance.TryFromLevel(level, out Resistance? resistance));

        Assert.Null(resistance);
    }
}
