using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>AC-058 and R-062: Home, Workouts and History show their data, their empty states and a next action.</summary>
public sealed class TopLevelScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task HomeOffersAFreeWorkoutWhenNoWorkoutIsOpen()
    {
        Navigator navigator = await StartAsync();
        HomeViewModel home = Assert.IsType<HomeViewModel>(navigator.Current);

        Assert.False(home.HasOpenWorkout);
        Assert.True(home.StartFreeCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task HomeStartsAFreeWorkoutAndOpensTheActiveWorkout()
    {
        Navigator navigator = await StartAsync();
        HomeViewModel home = Assert.IsType<HomeViewModel>(navigator.Current);

        await home.StartFreeCommand.ExecuteAsync();

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        WorkoutSession? open = await _workspace.Services.Sessions.FindOpenAsync(TestWorkspace.Cancel);
        Assert.Equal(open!.Id, active.SessionId);
        Assert.False(active.IsTopLevel);
    }

    [Fact]
    public async Task BackFromTheActiveWorkoutGoesHomeAndKeepsTheWorkoutOpen()
    {
        Navigator navigator = await StartAsync();
        await Assert.IsType<HomeViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync();
        Guid sessionId = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current).SessionId;

        Assert.True(await navigator.GoBackAsync());

        HomeViewModel home = Assert.IsType<HomeViewModel>(navigator.Current);
        Assert.True(home.HasOpenWorkout);
        WorkoutSession? open = await _workspace.Services.Sessions.FindOpenAsync(TestWorkspace.Cancel);
        Assert.Equal(sessionId, open!.Id);
        Assert.Equal(WorkoutSessionState.Active, open.State);
    }

    [Fact]
    public async Task HomeResumesTheOpenWorkoutAfterARestart()
    {
        Guid sessionId = (await _workspace.Services.Sessions.StartAsync(TestWorkspace.Cancel)).Session!.Id;
        _workspace.Restart();
        Navigator navigator = await StartAsync();
        HomeViewModel home = Assert.IsType<HomeViewModel>(navigator.Current);
        Assert.True(home.HasOpenWorkout);

        await home.ResumeCommand.ExecuteAsync();

        Assert.Equal(sessionId, Assert.IsType<ActiveWorkoutViewModel>(navigator.Current).SessionId);
    }

    [Fact]
    public async Task SettingsChangesTheDisplayUnits()
    {
        Navigator navigator = await StartAsync();
        await Assert.IsType<HomeViewModel>(navigator.Current).OpenSettingsCommand.ExecuteAsync();
        SettingsViewModel settings = Assert.IsType<SettingsViewModel>(navigator.Current);

        await settings.UsePoundsCommand.ExecuteAsync();
        await settings.UseMilesCommand.ExecuteAsync();

        Assert.Equal(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles), await _workspace.Services.Settings.GetDisplayUnitsAsync(TestWorkspace.Cancel));
        Assert.True(settings.UsePounds);
        Assert.True(settings.UseMiles);

        await settings.UseKilogramsCommand.ExecuteAsync();
        await settings.UseKilometresCommand.ExecuteAsync();

        Assert.Equal(DisplayUnits.Default, await _workspace.Services.Settings.GetDisplayUnitsAsync(TestWorkspace.Cancel));
        Assert.False(settings.UsePounds);
        Assert.False(settings.UseMiles);
    }

    [Fact]
    public async Task WorkoutsShowsTheEmptyStateWithAFreeWorkoutAction()
    {
        Navigator navigator = await StartAsync();
        await navigator.ShowTabAsync(Tab.Workouts);
        WorkoutsViewModel workouts = Assert.IsType<WorkoutsViewModel>(navigator.Current);

        Assert.True(workouts.IsEmpty);
        Assert.Empty(workouts.Routines);
        Assert.True(workouts.StartFreeCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task WorkoutsStartsARoutine()
    {
        Guid routineId = Guid.NewGuid();
        _ = await _workspace.Services.Routines.CreateAsync(routineId, "Legs", TestWorkspace.Cancel);
        _ = await _workspace.Services.Routines.AddActivityAsync(routineId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel);
        Navigator navigator = await StartAsync();
        await navigator.ShowTabAsync(Tab.Workouts);
        WorkoutsViewModel workouts = Assert.IsType<WorkoutsViewModel>(navigator.Current);
        RoutineItem legs = Assert.Single(workouts.Routines);
        Assert.Equal("Legs", legs.Name);
        Assert.False(workouts.IsEmpty);

        await legs.StartCommand.ExecuteAsync();

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        WorkoutSession? open = await _workspace.Services.Sessions.FindOpenAsync(TestWorkspace.Cancel);
        Assert.Equal(open!.Id, active.SessionId);
        _ = Assert.Single(open.Activities);
    }

    [Fact]
    public async Task HistoryShowsTheEmptyStateWithAFreeWorkoutAction()
    {
        Navigator navigator = await StartAsync();
        await navigator.ShowTabAsync(Tab.History);
        HistoryViewModel history = Assert.IsType<HistoryViewModel>(navigator.Current);

        Assert.True(history.IsEmpty);
        Assert.True(history.StartFreeCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task HistoryListsFinishedWorkoutsNewestFirstAndOpensTheDetail()
    {
        Guid older = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        Guid newer = await _workspace.FinishedWorkoutAsync(sets: 3);
        Navigator navigator = await StartAsync();
        await navigator.ShowTabAsync(Tab.History);
        HistoryViewModel history = Assert.IsType<HistoryViewModel>(navigator.Current);

        Assert.Equal([newer, older], [.. System.Linq.Enumerable.Select(history.Workouts(), static item => item.SessionId)]);
        Assert.Equal("18:02 to 18:08", history.Workouts()[0].Times);
        Assert.Equal("6:00", history.Workouts()[0].Duration);

        await history.Workouts()[0].OpenCommand.ExecuteAsync();

        WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);
        Assert.Equal(newer, detail.SessionId);
    }

    private async Task<Navigator> StartAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        return navigator;
    }
}
