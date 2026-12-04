using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class RepetitionsTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    [InlineData(1000)]
    public void ACountFromOneToOneThousandIsValid(int count)
    {
        Assert.True(Repetitions.TryFromCount(count, out Repetitions? repetitions));

        Assert.Equal(count, repetitions.Count);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1001)]
    public void ACountOutsideOneToOneThousandIsInvalid(int count)
    {
        Assert.False(Repetitions.TryFromCount(count, out Repetitions? repetitions));

        Assert.Null(repetitions);
    }
}
