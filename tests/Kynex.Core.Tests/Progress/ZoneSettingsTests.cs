using Kynex.Core.Progress;
using Xunit;

namespace Kynex.Core.Tests.Progress;

/// <summary>P-002 and HR-001 step 6: the zone settings, their defaults and the snapshot that a workout freezes.</summary>
public sealed class ZoneSettingsTests
{
    [Fact]
    public void TheDefaultsAreFiveZonesAtFiftyToOneHundredPercentWithNoMaximum()
    {
        ZoneSettings settings = ZoneSettings.Default;

        Assert.Equal([50, 60, 70, 80, 90, 100], settings.Percents);
        Assert.Null(settings.Age);
        Assert.Null(settings.MaximumBpm);
        Assert.Equal(MaximumSource.None, settings.Source);
        Assert.Null(settings.EffectiveMaximumBpm);
    }

    [Fact]
    public void WithNoAgeAndNoMaximumTheSnapshotIsNotConfigured()
    {
        ZoneSnapshot snapshot = ZoneSnapshot.Freeze(ZoneSettings.Default);

        Assert.False(snapshot.IsConfigured);
        Assert.Equal(MaximumSource.None, snapshot.Source);
        Assert.Null(snapshot.MaximumBpm);
        Assert.Empty(snapshot.Boundaries);
        Assert.Null(snapshot.ZoneOf(150));
    }

    [Fact]
    public void AnAgeGivesTheRoughEstimateTwoHundredTwentyMinusAge()
    {
        Assert.True(ZoneSettings.TryCreate(age: 40, maximumBpm: null, ZoneSettings.DefaultPercents, out ZoneSettings? settings));

        ZoneSnapshot snapshot = ZoneSnapshot.Freeze(settings);

        Assert.Equal(MaximumSource.AgeEstimate, snapshot.Source);
        Assert.Equal(180, snapshot.MaximumBpm);
        Assert.Equal([90, 108, 126, 144, 162, 180], snapshot.Boundaries);
    }

    [Fact]
    public void AGivenMaximumComesBeforeTheEstimate()
    {
        Assert.True(ZoneSettings.TryCreate(age: 40, maximumBpm: 190, ZoneSettings.DefaultPercents, out ZoneSettings? settings));

        ZoneSnapshot snapshot = ZoneSnapshot.Freeze(settings);

        Assert.Equal(MaximumSource.Entered, snapshot.Source);
        Assert.Equal(190, snapshot.MaximumBpm);
        Assert.Equal([95, 114, 133, 152, 171, 190], snapshot.Boundaries);
    }

    [Fact]
    public void ABoundaryRoundsHalfAwayFromZero()
    {
        Assert.True(ZoneSettings.TryCreate(age: null, maximumBpm: 185, ZoneSettings.DefaultPercents, out ZoneSettings? settings));

        Assert.Equal([93, 111, 130, 148, 167, 185], ZoneSnapshot.Freeze(settings).Boundaries);
    }

    [Fact]
    public void EditedPercentagesGiveTheirBoundaries()
    {
        Assert.True(ZoneSettings.TryCreate(age: null, maximumBpm: 200, [55, 65, 75, 85, 92, 100], out ZoneSettings? settings));

        ZoneSnapshot snapshot = ZoneSnapshot.Freeze(settings);

        Assert.Equal([110, 130, 150, 170, 184, 200], snapshot.Boundaries);
        Assert.Equal(1, snapshot.ZoneOf(110));
        Assert.Equal(5, snapshot.ZoneOf(200));
        Assert.Null(snapshot.ZoneOf(109));
        Assert.Null(snapshot.ZoneOf(201));
    }

    [Theory]
    [InlineData(12, null)]
    [InlineData(101, null)]
    [InlineData(null, 99)]
    [InlineData(null, 251)]
    public void AnAgeOrAMaximumOutsideItsLimitsIsRefused(int? age, int? maximum)
    {
        Assert.False(ZoneSettings.TryCreate(age, maximum, ZoneSettings.DefaultPercents, out ZoneSettings? settings));
        Assert.Null(settings);
    }

    [Theory]
    [InlineData(13, null)]
    [InlineData(100, null)]
    [InlineData(null, 100)]
    [InlineData(null, 250)]
    public void TheLimitsThemselvesAreAccepted(int? age, int? maximum)
    {
        Assert.True(ZoneSettings.TryCreate(age, maximum, ZoneSettings.DefaultPercents, out _));
    }

    [Fact]
    public void PercentagesThatDoNotRiseStrictlyOrLeaveTheirLimitsAreRefused()
    {
        Assert.False(ZoneSettings.TryCreate(age: null, maximumBpm: 200, [50, 60, 60, 80, 90, 100], out _));
        Assert.False(ZoneSettings.TryCreate(age: null, maximumBpm: 200, [50, 70, 60, 80, 90, 100], out _));
        Assert.False(ZoneSettings.TryCreate(age: null, maximumBpm: 200, [29, 60, 70, 80, 90, 100], out _));
        Assert.False(ZoneSettings.TryCreate(age: null, maximumBpm: 200, [50, 60, 70, 80, 90, 101], out _));
        Assert.False(ZoneSettings.TryCreate(age: null, maximumBpm: 200, [50, 60, 70, 80, 90], out _));
        Assert.True(ZoneSettings.TryCreate(age: null, maximumBpm: 200, [30, 31, 32, 33, 34, 35], out _));
    }

    [Fact]
    public void AStoredSnapshotIsRestoredOnlyWhenItIsValid()
    {
        Assert.True(ZoneSnapshot.TryRestore(MaximumSource.Entered, 200, [100, 120, 140, 160, 180, 200], out ZoneSnapshot? snapshot));
        Assert.Equal(3, snapshot.ZoneOf(150));
        Assert.True(ZoneSnapshot.TryRestore(MaximumSource.None, maximumBpm: null, [], out ZoneSnapshot? none));
        Assert.False(none.IsConfigured);

        Assert.False(ZoneSnapshot.TryRestore(MaximumSource.None, 200, [], out _));
        Assert.False(ZoneSnapshot.TryRestore(MaximumSource.Entered, 200, [100, 120, 120, 160, 180, 200], out _));
        Assert.False(ZoneSnapshot.TryRestore(MaximumSource.AgeEstimate, maximumBpm: null, [100, 120, 140, 160, 180, 200], out _));
        Assert.False(ZoneSnapshot.TryRestore(MaximumSource.Entered, 200, [100, 120, 140, 160, 180], out _));
    }
}
