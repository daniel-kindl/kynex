using Kynex.Core.HeartRate;
using Xunit;

namespace Kynex.Core.Tests.HeartRate;

/// <summary>A sensor that a scan finds keeps a name that fits the store, with no broken character.</summary>
public sealed class HeartRateSensorTests
{
    private const string ADDRESS = "A0:B1:C2:D3:E4:F5";

    [Fact]
    public void AnAdvertisedNameThatFitsStaysTheSame()
    {
        Assert.Equal("Strap", HeartRateSensor.Advertised(ADDRESS, "Strap").Name);
    }

    [Fact]
    public void AnAdvertisementWithNoNameGivesAnEmptyName()
    {
        Assert.Equal(string.Empty, HeartRateSensor.Advertised(ADDRESS, name: null).Name);
    }

    [Fact]
    public void ALongAdvertisedNameIsCutToTheStoreLimit()
    {
        HeartRateSensor sensor = HeartRateSensor.Advertised(ADDRESS, new string('a', 300));

        Assert.Equal(new string('a', 248), sensor.Name);
    }

    [Fact]
    public void TheCutNeverSplitsACharacterThatUsesTwoCodeUnits()
    {
        string name = new string('a', 247) + "\U0001F493b";

        HeartRateSensor sensor = HeartRateSensor.Advertised(ADDRESS, name);

        Assert.Equal(new string('a', 247), sensor.Name);
    }
}
