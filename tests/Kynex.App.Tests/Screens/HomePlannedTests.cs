using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>UC-08: Home lists the routines that are planned for today and not skipped or done, and starts one with a tap.</summary>
public sealed class HomePlannedTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task HomeShowsNothingPlannedWhenTheScheduleIsEmpty()
    {
        HomeViewModel home = Assert.IsType<HomeViewModel>((await StartAsync()).Current);

        Assert.Empty(home.Planned.Items);
        Assert.False(home.ShowsPlanned);
    }

    [Fact]
    public async Task HomeListsTheRoutinePlannedForTodayWithItsReminderAndStartsIt()
    {
        Guid routineId = await _workspace.PlanAsync("Legs", DayOfWeek.Saturday, new TimeOnly(19, 0));
        Navigator navigator = await StartAsync();
        HomeViewModel home = Assert.IsType<HomeViewModel>(navigator.Current);

        RoutineItem planned = Assert.Single(home.Planned.Items);
        Assert.Equal((routineId, "Legs", "Reminder at 19:00"), (planned.RoutineId, planned.Name, planned.Detail));
        Assert.True(home.ShowsPlanned);

        await planned.StartCommand.ExecuteAsync();

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        WorkoutSession? open = await _workspace.Services.Sessions.FindOpenAsync(TestWorkspace.Cancel);
        Assert.Equal(open!.Id, active.SessionId);
        _ = Assert.Single(open.Activities);
    }

    [Fact]
    public async Task HomeDoesNotListARoutinePlannedForAnotherWeekday()
    {
        _ = await _workspace.PlanAsync("Legs", DayOfWeek.Monday, time: null);

        HomeViewModel home = Assert.IsType<HomeViewModel>((await StartAsync()).Current);

        Assert.Empty(home.Planned.Items);
    }

    [Fact]
    public async Task HomeDoesNotListASkippedRoutine()
    {
        _ = await _workspace.PlanAsync("Legs", DayOfWeek.Saturday, time: null);
        PlannedRoutine today = Assert.Single((await _workspace.Services.Schedule.ReadAsync(TestWorkspace.Cancel)).Planned);
        Assert.Equal(ScheduleCommandOutcome.Applied, await _workspace.Services.Schedule.SkipAsync(today.AssignmentId, today.NextDate, TestWorkspace.Cancel));

        HomeViewModel home = Assert.IsType<HomeViewModel>((await StartAsync()).Current);

        Assert.Empty(home.Planned.Items);
        Assert.False(home.ShowsPlanned);
    }

    [Fact]
    public async Task HomeDoesNotListARoutineThatTheUserAlreadyTrainedToday()
    {
        _ = await _workspace.PlanAsync("Legs", DayOfWeek.Saturday, time: null);
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);

        HomeViewModel home = Assert.IsType<HomeViewModel>((await StartAsync()).Current);

        Assert.Empty(home.Planned.Items);
    }

    [Fact]
    public async Task HomeHidesThePlannedRoutinesWhileAWorkoutIsOpen()
    {
        _ = await _workspace.PlanAsync("Legs", DayOfWeek.Saturday, time: null);
        _ = await _workspace.Services.Sessions.StartAsync(TestWorkspace.Cancel);

        HomeViewModel home = Assert.IsType<HomeViewModel>((await StartAsync()).Current);

        _ = Assert.Single(home.Planned.Items);
        Assert.False(home.ShowsPlanned);
    }

    [Fact]
    public async Task SettingsFromHomeOpensTheWeeklySchedule()
    {
        Navigator navigator = await StartAsync();
        HomeViewModel home = Assert.IsType<HomeViewModel>(navigator.Current);

        await home.OpenSettingsCommand.ExecuteAsync();
        await Assert.IsType<SettingsViewModel>(navigator.Current).OpenScheduleCommand.ExecuteAsync();

        _ = Assert.IsType<ScheduleViewModel>(navigator.Current);
        Assert.True(await navigator.GoBackAsync());
        _ = Assert.IsType<SettingsViewModel>(navigator.Current);
        Assert.True(await navigator.GoBackAsync());
        _ = Assert.IsType<HomeViewModel>(navigator.Current);
    }

    private async Task<Navigator> StartAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        return navigator;
    }
}
