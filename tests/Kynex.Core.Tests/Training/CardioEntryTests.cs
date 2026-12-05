using System;
using System.Linq;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class CardioEntryTests
{
    [Fact]
    public void AnEntryWithNoDistanceAndNoResistanceKeepsBothAbsent()
    {
        CardioEntry entry = new(CardioType.Running, distance: null, resistance: null);

        Assert.Equal(CardioType.Running, entry.Type);
        Assert.Null(entry.Distance);
        Assert.Null(entry.Resistance);
    }

    [Fact]
    public void AnEntryKeepsTheDistanceAndResistanceThatWereGiven()
    {
        Assert.True(Distance.TryFromMetres(20_000, out Distance? distance));
        Assert.True(Resistance.TryFromLevel(8, out Resistance? resistance));

        CardioEntry entry = new(CardioType.IndoorCycling, distance, resistance);

        Assert.Equal(distance, entry.Distance);
        Assert.Equal(resistance, entry.Resistance);
    }

    [Fact]
    public void AnUndefinedCardioTypeIsRefused()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(static () => new CardioEntry((CardioType)99, distance: null, resistance: null));
    }

    [Fact]
    public void TheCardioTypesKeepTheirValues()
    {
        Assert.Equal(
            [(0, "IndoorCycling"), (1, "Running"), (2, "Walking"), (3, "GenericCardio")],
            Enum.GetValues<CardioType>().Select(static type => ((int)type, type.ToString())));
    }
}
