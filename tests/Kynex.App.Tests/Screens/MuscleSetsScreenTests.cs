using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>R11: History opens the working sets of each muscle in a week, from the week of today back to the first workout.</summary>
public sealed class MuscleSetsScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task ThePageOpensOnTheWeekOfTodayAndGoesBackToTheFirstWorkout()
    {
        // The first workout is on Saturday 5 December. Two weeks later is Saturday 19 December.
        _ = await _workspace.FinishedWorkoutAsync(sets: 3);
        _workspace.Clock.Advance(TimeSpan.FromDays(14));
        _ = await _workspace.FinishedBodyweightWorkoutAsync(sets: 2);

        MuscleSetsViewModel page = await OpenAsync();

        Assert.Equal("14 Dec to 20 Dec", page.WeekText);
        Assert.Equal(("[Muscle.Back]", "2", 2, 2), Values(page.Rows[0]));
        Assert.Equal(11, page.Rows.Count);
        Assert.All(page.Rows.Skip(1), static row => Assert.False(row.HasSets));
        Assert.False(page.NextCommand.CanExecute(parameter: null));

        await page.PreviousCommand.ExecuteAsync();
        Assert.Equal("7 Dec to 13 Dec", page.WeekText);
        Assert.All(page.Rows, static row => Assert.Equal("0", row.Count));

        await page.PreviousCommand.ExecuteAsync();
        Assert.Equal("30 Nov to 6 Dec", page.WeekText);
        Assert.Equal([("[Muscle.Quadriceps]", "3", 3, 3), ("[Muscle.Glutes]", "3", 3, 3)], page.Rows.Take(2).Select(Values));
        Assert.False(page.PreviousCommand.CanExecute(parameter: null));

        await page.NextCommand.ExecuteAsync();
        Assert.Equal("7 Dec to 13 Dec", page.WeekText);
    }

    [Fact]
    public async Task AFailedReadSaysSoAndShowsNoCounts()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        HistoryViewModel history = await ShowHistoryAsync();
        _ = _workspace.Sessions.FailedReads.Add("read-set-counts");

        await history.MuscleSets.OpenCommand.ExecuteAsync();

        MuscleSetsViewModel page = Assert.IsType<MuscleSetsViewModel>(_navigator.Current);
        Assert.True(page.HasStatus);
        Assert.False(page.HasRows);
    }

    [Fact]
    public async Task HistoryWithoutAWorkoutHasNoButtonForThePage()
    {
        Assert.False((await ShowHistoryAsync()).HasWorkouts);

        _ = await _workspace.FinishedWorkoutAsync(sets: 1);

        Assert.True((await ShowHistoryAsync()).HasWorkouts);
    }

    private static (string Name, string Count, int Sets, int Maximum) Values(MuscleRow row)
    {
        return (row.Name, row.Count, row.Sets, row.Maximum);
    }

    private async Task<MuscleSetsViewModel> OpenAsync()
    {
        await (await ShowHistoryAsync().ConfigureAwait(false)).MuscleSets.OpenCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<MuscleSetsViewModel>(_navigator.Current);
    }

    private async Task<HistoryViewModel> ShowHistoryAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.History).ConfigureAwait(false);
        return Assert.IsType<HistoryViewModel>(_navigator.Current);
    }
}
