using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Progress;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// HR-001 step 6 and AC-026 (UI): the zone settings have defaults and a not configured state. A saved change shows each
/// zone in bpm and applies only to workouts that start after it. A value that is not valid changes nothing.
/// </summary>
public sealed class HeartRateZonesScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheScreenShowsTheDefaultLimitsAndTheNotConfiguredState()
    {
        HeartRateZonesViewModel zones = await OpenAsync();

        Assert.Equal(string.Empty, zones.AgeText);
        Assert.Equal(string.Empty, zones.MaximumText);
        Assert.Equal(["50", "60", "70", "80", "90", "100"], zones.Limits.Select(static limit => limit.Text), StringComparer.Ordinal);
        Assert.Equal(
            ["Zone 1 starts at", "Zone 2 starts at", "Zone 3 starts at", "Zone 4 starts at", "Zone 5 starts at", "Zone 5 ends at"],
            zones.Limits.Select(static limit => limit.Label), StringComparer.Ordinal);
        Assert.Equal("[ZonesNotConfigured]", zones.StateText);
        Assert.Empty(zones.Zones);
        Assert.False(zones.HasZones);
    }

    [Fact]
    public async Task SaveStoresAnEnteredMaximumAndShowsEachZoneInBpm()
    {
        HeartRateZonesViewModel zones = await OpenAsync();
        zones.MaximumText = "190";

        await zones.SaveCommand.ExecuteAsync();

        ZoneSettings stored = await _workspace.Services.Settings.GetZoneSettingsAsync(TestWorkspace.Cancel);
        Assert.Equal(190, stored.MaximumBpm);
        Assert.Null(stored.Age);
        Assert.Equal("[StatusZonesSaved]", zones.Status);
        Assert.True(zones.IsSaved);
        Assert.Equal("Maximum 190 bpm, entered", zones.StateText);
        Assert.True(zones.HasZones);
        Assert.Equal(
            [
                ("Zone 1", "95 to 113 bpm"),
                ("Zone 2", "114 to 132 bpm"),
                ("Zone 3", "133 to 151 bpm"),
                ("Zone 4", "152 to 170 bpm"),
                ("Zone 5", "171 to 190 bpm"),
            ],
            zones.Zones.Select(static line => (line.Label, line.Value)));
    }

    [Fact]
    public async Task AnAgeGivesTheEstimateAndCustomLimitsSurviveARestart()
    {
        HeartRateZonesViewModel zones = await OpenAsync();
        zones.AgeText = "40";
        string[] limits = ["55", "65", "75", "85", "92", "100"];
        foreach ((ZoneLimitEntry limit, string text) in zones.Limits.Zip(limits))
        {
            limit.Text = text;
        }

        await zones.SaveCommand.ExecuteAsync();
        _workspace.Restart();
        HeartRateZonesViewModel reopened = await OpenAsync();

        Assert.Equal("40", reopened.AgeText);
        Assert.Equal(string.Empty, reopened.MaximumText);
        Assert.Equal(limits, reopened.Limits.Select(static limit => limit.Text), StringComparer.Ordinal);
        Assert.Equal("Maximum 180 bpm, estimated", reopened.StateText);
        Assert.Equal(("Zone 1", "99 to 116 bpm"), (reopened.Zones[0].Label, reopened.Zones[0].Value));
        Assert.Equal(("Zone 5", "166 to 180 bpm"), (reopened.Zones[4].Label, reopened.Zones[4].Value));
    }

    [Theory]
    [InlineData("12", "", -1, "")]
    [InlineData("101", "", -1, "")]
    [InlineData("forty", "", -1, "")]
    [InlineData("", "99", -1, "")]
    [InlineData("", "251", -1, "")]
    [InlineData("", "190", 0, "29")]
    [InlineData("", "190", 5, "101")]
    [InlineData("", "190", 1, "50")]
    [InlineData("", "190", 2, "")]
    public async Task AValueThatIsNotValidShowsAStatusAndChangesNothing(string age, string maximum, int limitIndex, string limitText)
    {
        HeartRateZonesViewModel zones = await OpenAsync();
        zones.AgeText = age;
        zones.MaximumText = maximum;
        if (limitIndex >= 0)
        {
            zones.Limits[limitIndex].Text = limitText;
        }

        await zones.SaveCommand.ExecuteAsync();

        Assert.Equal("[StatusInvalidZones]", zones.Status);
        Assert.False(zones.IsSaved);
        Assert.Equal(ZoneSettings.Default, await _workspace.Services.Settings.GetZoneSettingsAsync(TestWorkspace.Cancel));
        Assert.Equal(age, zones.AgeText);
        Assert.Equal(maximum, zones.MaximumText);
        Assert.Equal("[ZonesNotConfigured]", zones.StateText);
    }

    [Fact]
    public async Task AnEmptyAgeAndMaximumSaveTheNotConfiguredState()
    {
        HeartRateZonesViewModel zones = await OpenAsync();
        zones.MaximumText = "190";
        await zones.SaveCommand.ExecuteAsync();

        zones.MaximumText = " ";
        await zones.SaveCommand.ExecuteAsync();

        ZoneSettings stored = await _workspace.Services.Settings.GetZoneSettingsAsync(TestWorkspace.Cancel);
        Assert.Equal(MaximumSource.None, stored.Source);
        Assert.Equal("[ZonesNotConfigured]", zones.StateText);
        Assert.Empty(zones.Zones);
    }

    [Fact]
    public async Task UseTheDefaultLimitsAfterASaveRemovesTheSavedState()
    {
        HeartRateZonesViewModel zones = await OpenAsync();
        zones.MaximumText = "190";
        await zones.SaveCommand.ExecuteAsync();

        await zones.DefaultsCommand.ExecuteAsync();

        Assert.False(zones.IsSaved);
    }

    [Fact]
    public async Task UseTheDefaultLimitsResetsTheLimitsAndSavesNothing()
    {
        HeartRateZonesViewModel zones = await OpenAsync();
        zones.MaximumText = "190";
        zones.Limits[0].Text = "55";

        await zones.DefaultsCommand.ExecuteAsync();

        Assert.Equal(["50", "60", "70", "80", "90", "100"], zones.Limits.Select(static limit => limit.Text), StringComparer.Ordinal);
        Assert.Equal("190", zones.MaximumText);
        Assert.Equal(ZoneSettings.Default, await _workspace.Services.Settings.GetZoneSettingsAsync(TestWorkspace.Cancel));
    }

    [Fact]
    public async Task ASavedChangeAppliesOnlyToWorkoutsThatStartAfterIt()
    {
        Guid before = await _workspace.FinishedWorkoutAsync(sets: 1);
        HeartRateZonesViewModel zones = await OpenAsync();
        zones.MaximumText = "190";
        await zones.SaveCommand.ExecuteAsync();
        Guid after = await _workspace.FinishedWorkoutAsync(sets: 1);

        WorkoutProgress earlier = (await _workspace.Services.Sessions.Progress.FindAsync(before, TestWorkspace.Cancel))!;
        WorkoutProgress later = (await _workspace.Services.Sessions.Progress.FindAsync(after, TestWorkspace.Cancel))!;
        Assert.False(earlier.Current!.Zones.IsConfigured);
        Assert.Equal(190, later.Current!.Zones.MaximumBpm);
    }

    [Fact]
    public async Task BackReturnsToTheScreenBefore()
    {
        HeartRateZonesViewModel zones = await OpenAsync();

        await zones.BackCommand.ExecuteAsync();

        _ = Assert.IsType<HomeViewModel>(_navigator.Current);
    }

    [Fact]
    public async Task SettingsOpensTheZoneSettingsAndBackReturnsToSettings()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator));
        await Assert.IsType<HomeViewModel>(_navigator.Current).OpenSettingsCommand.ExecuteAsync();
        SettingsViewModel settings = Assert.IsType<SettingsViewModel>(_navigator.Current);

        await settings.OpenZonesCommand.ExecuteAsync();
        HeartRateZonesViewModel zones = Assert.IsType<HeartRateZonesViewModel>(_navigator.Current);
        await zones.BackCommand.ExecuteAsync();

        Assert.Same(settings, _navigator.Current);
    }

    private async Task<HeartRateZonesViewModel> OpenAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowZonesAsync().ConfigureAwait(false);
        return Assert.IsType<HeartRateZonesViewModel>(_navigator.Current);
    }
}
