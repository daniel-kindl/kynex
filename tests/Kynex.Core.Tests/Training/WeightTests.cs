using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class WeightTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("0.5")]
    [InlineData("102.5")]
    [InlineData("1000")]
    public void AWeightFromZeroToOneThousandKilogramsIsValid(string kilograms)
    {
        decimal value = decimal.Parse(kilograms, System.Globalization.CultureInfo.InvariantCulture);

        Assert.True(Weight.TryFromKilograms(value, out Weight? weight));

        Assert.Equal(value, weight.Kilograms);
    }

    [Theory]
    [InlineData("-0.001")]
    [InlineData("-20")]
    [InlineData("1000.001")]
    [InlineData("5000")]
    public void AWeightOutsideZeroToOneThousandKilogramsIsInvalid(string kilograms)
    {
        decimal value = decimal.Parse(kilograms, System.Globalization.CultureInfo.InvariantCulture);

        Assert.False(Weight.TryFromKilograms(value, out Weight? weight));

        Assert.Null(weight);
    }

    [Theory]
    [InlineData("0.5")]
    [InlineData("1")]
    [InlineData("2.5")]
    [InlineData("45")]
    [InlineData("135")]
    [InlineData("225.25")]
    [InlineData("2204.6")]
    public void APoundValueConvertsToKilogramsAndBackWithoutChange(string pounds)
    {
        decimal value = decimal.Parse(pounds, System.Globalization.CultureInfo.InvariantCulture);

        Assert.True(Weight.TryFromPounds(value, out Weight? weight));

        Assert.Equal(value, weight.Pounds);
    }

    [Fact]
    public void OnePoundIsExactlyTheInternationalPound()
    {
        Assert.True(Weight.TryFromPounds(1m, out Weight? weight));

        Assert.Equal(0.45359237m, weight.Kilograms);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("2204.63")]
    [InlineData("79228162514264337593543950335")]
    public void APoundValueOutsideZeroToOneThousandKilogramsIsInvalid(string pounds)
    {
        decimal value = decimal.Parse(pounds, System.Globalization.CultureInfo.InvariantCulture);

        Assert.False(Weight.TryFromPounds(value, out Weight? weight));

        Assert.Null(weight);
    }

    [Fact]
    public void AKilogramValueIsStoredAsEntered()
    {
        Assert.True(Weight.TryFromKilograms(72.5m, out Weight? weight));

        Assert.Equal("72.5", weight.Kilograms.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void WeightsWithTheSameValueAreEqual()
    {
        Assert.True(Weight.TryFromKilograms(20m, out Weight? first));
        Assert.True(Weight.TryFromKilograms(20.00m, out Weight? second));

        Assert.Equal(first, second);
    }
}
