using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>R24 (UI): the timed set keeps its state when its screen goes away, locks the workout while it runs, and a new screen restores what the set started with.</summary>
public sealed class ActiveTimedSetScreenTests : IDisposable
{
    private static readonly Guid s_plank = BuiltInIds.Of("plank");
    private static readonly Guid s_carry = BuiltInIds.Of("farmers-carry");

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task AFailedSaveWhileAnotherScreenShowsComesBackAsADraftOnTheNextWorkoutScreen()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(true);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(s_plank).ConfigureAwait(true);
        active.Entry.DurationText = "0:10";
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.Settings).ConfigureAwait(true);
        _workspace.Sessions.FailUpdates = true;
        ShellViewModel shell = new(navigator);

        for (int second = 0; second < 3 + 10; second++)
        {
            _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
            shell.Tick();
        }

        for (int attempt = 0; attempt < 200 && _workspace.Services.TimedRunner.IsSaving; attempt++)
        {
            await Task.Delay(25, TestWorkspace.Cancel).ConfigureAwait(true);
        }

        _workspace.Sessions.FailUpdates = false;
        ActiveWorkoutViewModel again = await OpenAsync(active.SessionId).ConfigureAwait(true);

        Assert.Equal("0:10", again.Entry.DurationText);
        Assert.True(again.HasStatus);
        Assert.False(again.Timed.HasNotice);
        Assert.Empty(await SavedSecondsAsync(again).ConfigureAwait(true));
        await again.CompleteSetCommand.ExecuteAsync().ConfigureAwait(true);
        Assert.Equal([10], await SavedSecondsAsync(again).ConfigureAwait(true));
    }

    [Fact]
    public async Task WhileATimedSetRunsNoExerciseAndNoCardioIsAdded()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:30").ConfigureAwait(true);
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        Advance(active, 3 + 5);

        Assert.False(active.OpenPickerCommand.CanExecute(parameter: null));
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
        await active.AddCardioAsync(CardioType.Running).ConfigureAwait(true);

        _ = Assert.Single(active.Activities);
        Assert.True(active.Timed.ShowsStop);
        Assert.True(active.Timed.StopCommand.CanExecute(parameter: null));
        Assert.Equal("0:25", active.Timed.BigText);
    }

    [Fact]
    public async Task ADelayedStartAlsoBlocksAddingAnExerciseAndTheEndOfTheWorkout()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:30").ConfigureAwait(true);
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;

        Task start = active.Timed.StartCommand.ExecuteAsync();
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
        await active.AddCardioAsync(CardioType.Running).ConfigureAwait(true);

        Assert.False(active.OpenPickerCommand.CanExecute(parameter: null));
        Assert.False(active.FinishCommand.CanExecute(parameter: null));
        Assert.False(active.DiscardCommand.CanExecute(parameter: null));
        gate.SetResult();
        await start.ConfigureAwait(true);
        _ = Assert.Single(active.Activities);
        Assert.True(active.Timed.IsLeadIn);
    }

    [Fact]
    public async Task FinishingWhileATimedSetRunsEndsTheTimerAndTheWorkout()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:30").ConfigureAwait(true);
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        Advance(active, 3 + 5);

        await active.FinishCommand.ExecuteAsync().ConfigureAwait(true);
        await active.Confirmation!.ConfirmCommand.ExecuteAsync().ConfigureAwait(true);

        Assert.True(active.Timed.IsIdle);
        Assert.Equal(WorkoutSessionState.Completed, (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(true))!.State);
        Assert.Null(await _workspace.Services.TimedSets.FindMarkerAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(true));
    }

    [Fact]
    public async Task ANewScreenRestoresTheWeightTheTargetAndTheWarmUpMarkOfTheRunningSet()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_carry, "0:10").ConfigureAwait(true);
        active.Entry.WeightText = "24";
        active.IsWarmup = true;
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        Advance(active, 3 + 2);

        ActiveWorkoutViewModel again = await OpenAsync(active.SessionId).ConfigureAwait(true);

        Assert.Equal("24", again.Entry.WeightText);
        Assert.Equal("0:10", again.Entry.DurationText);
        Assert.True(again.IsWarmup);
        Assert.True(again.Entry.IsLocked);
        Advance(again, 8);
        await WaitForIdleAsync(again).ConfigureAwait(true);
        WorkoutSession session = (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(true))!;
        WorkingSet set = Assert.Single(session.Activities.Single().Sets);
        Assert.Equal(24m, set.Measurement.Weight!.Kilograms);
        Assert.True(set.IsWarmup);
    }

    [Fact]
    public async Task AFailedSaveWhileTheSensorScreenCoversTheWorkoutShowsTheDraftAfterBack()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(true);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(s_plank).ConfigureAwait(true);
        active.Entry.DurationText = "0:10";
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        await navigator.ShowSensorsAsync().ConfigureAwait(true);
        _workspace.Sessions.FailUpdates = true;
        ShellViewModel shell = new(navigator);

        for (int second = 0; second < 3 + 10; second++)
        {
            _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
            shell.Tick();
        }

        for (int attempt = 0; attempt < 200 && _workspace.Services.TimedRunner.IsSaving; attempt++)
        {
            await Task.Delay(25, TestWorkspace.Cancel).ConfigureAwait(true);
        }

        _workspace.Sessions.FailUpdates = false;
        Assert.True(await navigator.GoBackAsync().ConfigureAwait(true));

        Assert.Same(active, navigator.Current);
        Assert.Equal("0:10", active.Entry.DurationText);
        Assert.True(active.HasStatus);
        Assert.True(active.Timed.IsIdle);
        Assert.Empty(await SavedSecondsAsync(active).ConfigureAwait(true));
    }

    [Fact]
    public async Task APauseWriteThatWaitsFreezesTheTimerBeforeTheTargetPasses()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10").ConfigureAwait(true);
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        Advance(active, 3 + 8);
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;

        Task pause = active.PauseCommand.ExecuteAsync();
        Advance(active, 5);
        gate.SetResult();
        await pause.ConfigureAwait(true);
        await Task.Delay(100, TestWorkspace.Cancel).ConfigureAwait(true);

        Assert.True(active.IsPaused);
        Assert.Equal(TimedSetState.Paused, active.Timed.Timer.State);
        Assert.Empty(await SavedSecondsAsync(active).ConfigureAwait(true));
        await active.ResumeCommand.ExecuteAsync().ConfigureAwait(true);
        Advance(active, 2);
        await WaitForIdleAsync(active).ConfigureAwait(true);
        Assert.Equal([10], await SavedSecondsAsync(active).ConfigureAwait(true));
    }

    [Fact]
    public async Task ASaveThatEndsWhileTheSensorScreenCoversTheWorkoutLeavesNothingLocked()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(true);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(s_plank).ConfigureAwait(true);
        active.Entry.DurationText = "0:10";
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;
        ShellViewModel shell = new(navigator);
        for (int second = 0; second < 3 + 10; second++)
        {
            _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
            shell.Tick();
        }

        Assert.True(active.IsSaving);
        await navigator.ShowSensorsAsync().ConfigureAwait(true);
        gate.SetResult();
        for (int attempt = 0; attempt < 200 && _workspace.Services.TimedRunner.IsSaving; attempt++)
        {
            await Task.Delay(25, TestWorkspace.Cancel).ConfigureAwait(true);
        }

        Assert.True(await navigator.GoBackAsync().ConfigureAwait(true));

        Assert.False(active.IsSaving);
        Assert.False(active.IsWriting);
        Assert.False(active.Entry.IsLocked);
        Assert.True(active.CompleteSetCommand.CanExecute(parameter: null));
        Assert.Equal([10], await SavedSecondsAsync(active).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheWarmUpMarkIsFixedFromStartUntilTheSetIsSaved()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10").ConfigureAwait(true);
        Assert.True(active.CanToggleWarmup);

        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        Assert.False(active.CanToggleWarmup);
        Advance(active, 3 + 2);
        await active.PauseCommand.ExecuteAsync().ConfigureAwait(true);
        Assert.False(active.CanToggleWarmup);
        await active.ResumeCommand.ExecuteAsync().ConfigureAwait(true);
        Advance(active, 8);
        await WaitForIdleAsync(active).ConfigureAwait(true);

        Assert.True(active.CanToggleWarmup);
    }

    [Fact]
    public async Task AWarmUpSavedUnderTheSensorScreenResetsTheMarkAndOffersTheNextSet()
    {
        (Navigator navigator, ActiveWorkoutViewModel active) = await StartCoveredAsync(s_plank, "0:10", warmUp: true).ConfigureAwait(true);

        await TickPastTargetAsync(navigator).ConfigureAwait(true);
        Assert.True(await navigator.GoBackAsync().ConfigureAwait(true));

        Assert.False(active.IsWarmup);
        Assert.True(active.IsRestRunning);
        Assert.Equal("0:10", active.Entry.DurationText);
        Assert.False(active.HasStatus);
        WorkoutSession session = (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(true))!;
        Assert.True(Assert.Single(session.Activities.Single().Sets).IsWarmup);
    }

    [Fact]
    public async Task AFailedSaveUnderTheSensorScreenKeepsTheWeightAndTheWarmUpMarkInTheDraft()
    {
        ActiveWorkoutViewModel first = await StartWithAsync(s_carry, "0:10").ConfigureAwait(true);
        first.Entry.WeightText = "20";
        await first.CompleteSetCommand.ExecuteAsync().ConfigureAwait(true);
        first.Entry.WeightText = "24";
        first.Entry.DurationText = "0:10";
        first.IsWarmup = true;
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(true);
        await navigator.ShowActiveAsync(first.SessionId).ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        active.Entry.WeightText = "24";
        active.Entry.DurationText = "0:10";
        active.IsWarmup = true;
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        await navigator.ShowSensorsAsync().ConfigureAwait(true);
        _workspace.Sessions.FailUpdates = true;

        await TickPastTargetAsync(navigator).ConfigureAwait(true);
        _workspace.Sessions.FailUpdates = false;
        Assert.True(await navigator.GoBackAsync().ConfigureAwait(true));

        Assert.Equal("24", active.Entry.WeightText);
        Assert.Equal("0:10", active.Entry.DurationText);
        Assert.True(active.IsWarmup);
        Assert.True(active.HasStatus);
    }

    private async Task<(Navigator Navigator, ActiveWorkoutViewModel Active)> StartCoveredAsync(Guid exercise, string target, bool warmUp)
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(true);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(exercise).ConfigureAwait(true);
        active.Entry.DurationText = target;
        active.IsWarmup = warmUp;
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        await navigator.ShowSensorsAsync().ConfigureAwait(true);
        return (navigator, active);
    }

    private async Task TickPastTargetAsync(Navigator navigator)
    {
        ShellViewModel shell = new(navigator);
        for (int second = 0; second < 3 + 10; second++)
        {
            _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
            shell.Tick();
        }

        for (int attempt = 0; attempt < 200 && _workspace.Services.TimedRunner.IsSaving; attempt++)
        {
            await Task.Delay(25, TestWorkspace.Cancel).ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartIsEnabledForTheNextSetAfterTheSetSaved(bool stopEarly)
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10").ConfigureAwait(true);
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        bool lastSeen = false;
        active.Timed.StartCommand.CanExecuteChanged += (_, _) => lastSeen = active.Timed.StartCommand.CanExecute(parameter: null);

        if (stopEarly)
        {
            Advance(active, 3 + 4);
            await active.Timed.StopCommand.ExecuteAsync().ConfigureAwait(true);
        }
        else
        {
            Advance(active, 3 + 10);
        }

        await WaitForIdleAsync(active).ConfigureAwait(true);

        _ = Assert.Single(await SavedSecondsAsync(active).ConfigureAwait(true));
        Assert.True(active.Timed.StartCommand.CanExecute(parameter: null));
        Assert.True(lastSeen, "The last change notice of Start said that it is off.");
    }

    [Fact]
    public async Task StartIsEnabledAfterAnOpenSetClosesThatWasOpenWhileTheTimerSaved()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10").ConfigureAwait(true);
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        Advance(active, 3 + 10);
        await WaitForIdleAsync(active).ConfigureAwait(true);
        active.Entry.DurationText = "0:10";
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync().ConfigureAwait(true);
        Assert.True(active.HasOpenSet);
        Advance(active, 3 + 10);
        await WaitForIdleAsync(active).ConfigureAwait(true);
        bool lastSeen = false;
        active.Timed.StartCommand.CanExecuteChanged += (_, _) => lastSeen = active.Timed.StartCommand.CanExecute(parameter: null);

        await active.CloseOpenSetCommand.ExecuteAsync().ConfigureAwait(true);

        Assert.Equal(2, (await SavedSecondsAsync(active).ConfigureAwait(true)).Count);
        Assert.True(active.Timed.StartCommand.CanExecute(parameter: null));
        Assert.True(lastSeen, "The last change notice of Start said that it is off.");
    }

    [Fact]
    public async Task ADoneSetCannotBeRemovedWhileATimedSetRuns()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10").ConfigureAwait(true);
        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);
        Advance(active, 3 + 10);
        await WaitForIdleAsync(active).ConfigureAwait(true);
        SetItem done = active.Selected!.Sets[0];
        bool lastSeen = true;
        done.RemoveCommand.CanExecuteChanged += (_, _) => lastSeen = done.RemoveCommand.CanExecute(parameter: null);
        active.Entry.DurationText = "0:10";

        await active.Timed.StartCommand.ExecuteAsync().ConfigureAwait(true);

        Assert.False(done.RemoveCommand.CanExecute(parameter: null));
        Assert.False(lastSeen, "The last change notice of Remove said that it is on.");
        Advance(active, 3 + 10);
        await WaitForIdleAsync(active).ConfigureAwait(true);
        Assert.True(active.Selected!.Sets[0].RemoveCommand.CanExecute(parameter: null));
    }

    private async Task<ActiveWorkoutViewModel> StartWithAsync(Guid exercise, string target)
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(exercise).ConfigureAwait(false);
        active.Entry.WeightText = active.Entry.ShowWeight ? "20" : string.Empty;
        active.Entry.DurationText = target;
        return active;
    }

    private async Task<ActiveWorkoutViewModel> OpenAsync(Guid sessionId)
    {
        Navigator navigator = new();
        ActiveWorkoutViewModel active = new(_workspace.Context(navigator), sessionId);
        await active.ActivateAsync().ConfigureAwait(false);
        return active;
    }

    private void Advance(ActiveWorkoutViewModel active, int seconds)
    {
        for (int second = 0; second < seconds; second++)
        {
            _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
            active.Tick();
        }
    }

    private static async Task WaitForIdleAsync(ActiveWorkoutViewModel active)
    {
        for (int attempt = 0; attempt < 200 && (!active.Timed.IsIdle || active.IsSaving); attempt++)
        {
            await Task.Delay(25, TestWorkspace.Cancel).ConfigureAwait(false);
        }
    }

    private async Task<System.Collections.Generic.IReadOnlyList<int>> SavedSecondsAsync(ActiveWorkoutViewModel active)
    {
        WorkoutSession session = (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
        return [.. session.Activities.SelectMany(static activity => activity.Sets).Select(static set => set.Measurement.Duration!.Seconds)];
    }
}
