using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>R6, R16, R24: the pulse of the process keeps the timers going without a screen, gives the cues once and describes the timer for the notification.</summary>
public sealed class TimerPulseTests : IDisposable
{
    private static readonly Guid s_plank = BuiltInIds.Of("plank");

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    private TimerPulse Pulse => _workspace.Services.Pulse;

    [Fact]
    public async Task ARestTicksTheLastThreeSecondsAndEndsOnceThroughThePulseAlone()
    {
        _ = await StartRestAsync();
        Pulse.Tick();
        _workspace.Cues.Calls.Clear();

        Advance(TimeSpan.FromSeconds(86));
        Pulse.Tick();
        Advance(TimeSpan.FromSeconds(1));
        Pulse.Tick();
        Advance(TimeSpan.FromSeconds(1));
        Pulse.Tick();
        Advance(TimeSpan.FromSeconds(1));
        Pulse.Tick();
        Advance(TimeSpan.FromSeconds(1));
        Pulse.Tick();
        Pulse.Tick();

        Assert.Equal(["count3", "count2", "count1", "rest"], _workspace.Cues.Calls);
    }

    [Fact]
    public async Task APausedWorkoutGivesNoRestCue()
    {
        (Guid sessionId, _) = await StartRestAsync();
        Pulse.Tick();
        Advance(TimeSpan.FromSeconds(86));
        Pulse.Tick();
        _ = await _workspace.Services.Sessions.PauseAsync(sessionId, TestWorkspace.Cancel);
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);
        _workspace.Cues.Calls.Clear();

        Advance(TimeSpan.FromMinutes(10));
        Pulse.Tick();

        Assert.Empty(_workspace.Cues.Calls);
        Assert.Equal(TimerKind.None, Pulse.Status.Kind);
    }

    [Fact]
    public async Task ASkippedRestGivesNoCue()
    {
        (Guid sessionId, _) = await StartRestAsync();
        Pulse.Tick();
        Advance(TimeSpan.FromSeconds(80));
        Pulse.Tick();
        _ = await _workspace.Services.Sessions.SkipRestAsync(sessionId, TestWorkspace.Cancel);
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);
        _workspace.Cues.Calls.Clear();

        Advance(TimeSpan.FromMinutes(1));
        Pulse.Tick();

        Assert.Empty(_workspace.Cues.Calls);
        Assert.Null(Pulse.NextTickDelay);
    }

    [Fact]
    public async Task ATimedSetSavesAtItsTargetWithNoScreenAndOnlyThePulse()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:10");
        await active.Timed.StartCommand.ExecuteAsync();
        active.Deactivate();

        for (int second = 0; second < 13; second++)
        {
            Advance(TimeSpan.FromSeconds(1));
            Pulse.Tick();
        }

        await WaitForSaveAsync(sessionId);
        Assert.Equal(1, Count("finished"));
        Assert.Equal(["lead3", "lead2", "lead1", "count3", "count2", "count1", "finished"], _workspace.Cues.Calls.Where(static call => !string.Equals(call, "rest", StringComparison.Ordinal)).ToList());
    }

    [Fact]
    public async Task ALateTickAfterALongSleepSavesTheSetAndSignalsTheTargetOnce()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:10");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(TimeSpan.FromMinutes(5));

        Pulse.Tick();
        Pulse.Tick();

        await WaitForSaveAsync(sessionId);
        Assert.Equal(["lead3", "finished"], _workspace.Cues.Calls.Where(static call => !string.Equals(call, "rest", StringComparison.Ordinal)).ToList());
    }

    [Fact]
    public async Task TheStatusDescribesTheLeadInTheRunAndTheRest()
    {
        (_, ActiveWorkoutViewModel active) = await StartTimedAsync("0:10");
        Assert.Equal(TimerKind.None, Pulse.Status.Kind);
        Assert.Null(Pulse.NextTickDelay);

        await active.Timed.StartCommand.ExecuteAsync();
        TimerStatus leadIn = Pulse.Status;
        Assert.Equal(TimerKind.LeadIn, leadIn.Kind);
        Assert.Equal(TimeSpan.FromSeconds(3), leadIn.Time);
        Assert.Equal(1, leadIn.SetNumber);
        Assert.True(leadIn.CanStop);
        Assert.True(leadIn.CountsDown);

        Advance(TimeSpan.FromSeconds(5));
        Pulse.Tick();
        TimerStatus run = Pulse.Status;
        Assert.Equal(TimerKind.Run, run.Kind);
        Assert.Equal(TimeSpan.FromSeconds(8), run.Time);
        Assert.False(string.IsNullOrEmpty(run.Name));
        Assert.True(run.CanStop);
        Assert.InRange(Pulse.NextTickDelay!.Value, TimeSpan.FromMilliseconds(20), TimeSpan.FromSeconds(1));

        Advance(TimeSpan.FromSeconds(8));
        Pulse.Tick();
        await WaitForIdleAsync(active);
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);
        TimerStatus rest = Pulse.Status;
        Assert.Equal(TimerKind.Rest, rest.Kind);
        Assert.Equal(TimeSpan.FromSeconds(90), rest.Time);
        Assert.False(rest.CanStop);
    }

    [Fact]
    public async Task TheOvertimeCountsUpAndNeedsNoMoreTicks()
    {
        (_, ActiveWorkoutViewModel active) = await StartTimedAsync("0:05", countOn: true);
        await active.Timed.StartCommand.ExecuteAsync();

        Advance(TimeSpan.FromSeconds(3 + 9));
        Pulse.Tick();

        TimerStatus status = Pulse.Status;
        Assert.Equal(TimerKind.Overtime, status.Kind);
        Assert.Equal(TimeSpan.FromSeconds(4), status.Time);
        Assert.False(status.CountsDown);
        Assert.True(status.CanStop);
        Assert.Null(Pulse.NextTickDelay);
        Assert.Equal(1, Count("finished"));
    }

    [Fact]
    public async Task TheStatusChangesOnlyAtAStateChange()
    {
        (_, ActiveWorkoutViewModel active) = await StartTimedAsync("0:10");
        int changes = 0;
        Pulse.StatusChanged += (_, _) => changes++;

        await active.Timed.StartCommand.ExecuteAsync();
        Assert.Equal(1, changes);

        for (int second = 0; second < 2; second++)
        {
            Advance(TimeSpan.FromSeconds(1));
            Pulse.Tick();
        }

        Assert.Equal(1, changes);
        Advance(TimeSpan.FromSeconds(1));
        Pulse.Tick();
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task StopSavesTheRealTimeAsTheStopButtonDoes()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(TimeSpan.FromSeconds(3 + 7));
        Pulse.Tick();

        await Pulse.StopTimedSetAsync(Pulse.Status.RunId);

        Assert.Equal([7], await SavedSecondsAsync(sessionId));
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);
        Assert.Equal(TimerKind.Rest, Pulse.Status.Kind);
    }

    [Fact]
    public async Task StopInTheLeadInCancelsAndSavesNothing()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(TimeSpan.FromSeconds(1));
        Pulse.Tick();

        await Pulse.StopTimedSetAsync(Pulse.Status.RunId);

        Assert.Empty(await SavedSecondsAsync(sessionId));
        Assert.Equal(TimerKind.None, Pulse.Status.Kind);
    }

    [Fact]
    public async Task StopDoesNothingWhileTheWorkoutIsPausedOrNothingRuns()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:30");
        await Pulse.StopTimedSetAsync(Guid.Empty);
        Assert.True(active.Timed.IsIdle);

        await active.Timed.StartCommand.ExecuteAsync();
        Advance(TimeSpan.FromSeconds(3 + 4));
        Pulse.Tick();
        Guid runId = Pulse.Status.RunId;
        await active.PauseCommand.ExecuteAsync();
        Assert.Equal(TimerKind.None, Pulse.Status.Kind);

        await Pulse.StopTimedSetAsync(runId);

        Assert.True(active.Timed.IsBusy);
        Assert.Empty(await SavedSecondsAsync(sessionId));
    }

    [Fact]
    public async Task AStopFromTheNotificationOfAnEarlierSetDoesNotStopTheNextSet()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(TimeSpan.FromSeconds(3 + 5));
        Pulse.Tick();
        Guid first = Pulse.Status.RunId;
        Assert.NotEqual(Guid.Empty, first);
        await Pulse.StopTimedSetAsync(first);
        await WaitForIdleAsync(active);
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);

        await active.Timed.StartCommand.ExecuteAsync();
        Advance(TimeSpan.FromSeconds(3 + 2));
        Pulse.Tick();
        Guid second = Pulse.Status.RunId;
        Assert.NotEqual(first, second);

        await Pulse.StopTimedSetAsync(first);
        Assert.Equal(TimerKind.Run, Pulse.Status.Kind);
        Assert.Equal([5], await SavedSecondsAsync(sessionId));

        await Pulse.StopTimedSetAsync(second);
        Assert.Equal([5, 2], await SavedSecondsAsync(sessionId));
    }

    [Fact]
    public async Task ACancelThatArrivesAfterTheLeadInSavesNothingAndKeepsTheRunGoing()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Guid runId = Pulse.Status.RunId;
        Assert.Equal(TimerKind.LeadIn, Pulse.Status.Kind);
        Advance(TimeSpan.FromSeconds(3 + 1));
        Pulse.Tick();

        await Pulse.CancelLeadInAsync(runId);

        Assert.Equal(TimerKind.Run, Pulse.Status.Kind);
        Assert.Empty(await SavedSecondsAsync(sessionId));
    }

    [Fact]
    public async Task ACancelThatArrivesAfterTheLeadInBeforeAnyTickSavesNothingAndKeepsTheRunGoing()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Guid runId = Pulse.Status.RunId;
        Advance(TimeSpan.FromSeconds(3 + 1));

        await Pulse.CancelLeadInAsync(runId);
        Pulse.Tick();

        Assert.Equal(TimerKind.Run, Pulse.Status.Kind);
        Assert.Empty(await SavedSecondsAsync(sessionId));
    }

    [Fact]
    public async Task ACancelInTheLeadInSavesNothingAndEndsTheRun()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(TimeSpan.FromSeconds(1));
        Pulse.Tick();

        await Pulse.CancelLeadInAsync(Pulse.Status.RunId);

        Assert.Equal(TimerKind.None, Pulse.Status.Kind);
        Assert.Empty(await SavedSecondsAsync(sessionId));
    }

    [Fact]
    public async Task APauseAndAResumeFromTheNotificationHoldAndContinueTheTimedSetWithNoScreen()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(TimeSpan.FromSeconds(3 + 4));
        Pulse.Tick();
        active.Deactivate();

        await Pulse.PauseWorkoutAsync();
        Advance(TimeSpan.FromMinutes(2));
        Pulse.Tick();
        await Task.Delay(100, TestWorkspace.Cancel);

        Assert.Equal(TimerKind.None, Pulse.Status.Kind);
        Assert.Empty(await SavedSecondsAsync(sessionId));

        await Pulse.ResumeWorkoutAsync();
        TimerStatus resumed = Pulse.Status;
        Assert.Equal(TimerKind.Run, resumed.Kind);
        Assert.InRange(resumed.Time, TimeSpan.FromSeconds(25), TimeSpan.FromSeconds(27));
    }

    [Fact]
    public async Task APauseOfTheWorkoutFromAnySourceHoldsTheTimedSetWithNoScreen()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(TimeSpan.FromSeconds(3 + 4));
        Pulse.Tick();
        active.Deactivate();

        _ = await _workspace.Services.Sessions.PauseAsync(sessionId, TestWorkspace.Cancel);
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);
        Pulse.Tick();
        Advance(TimeSpan.FromMinutes(2));
        Pulse.Tick();
        await Task.Delay(100, TestWorkspace.Cancel);

        Assert.Equal(TimerKind.None, Pulse.Status.Kind);
        Assert.Empty(await SavedSecondsAsync(sessionId));

        _ = await _workspace.Services.Sessions.ResumeAsync(sessionId, TestWorkspace.Cancel);
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);
        Pulse.Tick();
        Assert.Equal(TimerKind.Run, Pulse.Status.Kind);
    }

    [Fact]
    public async Task ARestPausedInsideTheLastThreeSecondsGivesNoCueAndKeepsItsHistory()
    {
        (Guid sessionId, _) = await StartRestAsync();
        Pulse.Tick();
        Advance(TimeSpan.FromMilliseconds(87_200));
        _ = await _workspace.Services.Sessions.PauseAsync(sessionId, TestWorkspace.Cancel);
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);
        _workspace.Cues.Calls.Clear();

        Advance(TimeSpan.FromMinutes(10));
        Pulse.Tick();
        Pulse.Tick();

        Assert.Empty(_workspace.Cues.Calls);
    }

    [Fact]
    public async Task ARunnerThatSavesNeedsAQuickTick()
    {
        (_, ActiveWorkoutViewModel active) = await StartTimedAsync("0:05");
        await active.Timed.StartCommand.ExecuteAsync();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;

        Advance(TimeSpan.FromSeconds(3 + 5));
        Pulse.Tick();

        Assert.Equal(TimeSpan.FromMilliseconds(250), Pulse.NextTickDelay);
        gate.SetResult();
        await WaitForIdleAsync(active);
    }

    private async Task<(Guid SessionId, ActiveWorkoutViewModel Active)> StartTimedAsync(string target, bool countOn = false)
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(true);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(s_plank).ConfigureAwait(true);
        if (countOn)
        {
            _ = await _workspace.Services.TimedSets.SetOvertimeAsync(s_plank, countsOn: true, TestWorkspace.Cancel).ConfigureAwait(true);
        }

        active.Entry.DurationText = target;
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(true);
        return (active.SessionId, active);
    }

    private async Task<(Guid SessionId, ActiveWorkoutViewModel Active)> StartRestAsync()
    {
        (Guid sessionId, ActiveWorkoutViewModel active) = await StartTimedAsync("0:10").ConfigureAwait(true);
        await active.CompleteSetCommand.ExecuteAsync().ConfigureAwait(true);
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(true);
        return (sessionId, active);
    }

    private int Count(string cue)
    {
        return _workspace.Cues.Calls.Count(call => string.Equals(call, cue, StringComparison.Ordinal));
    }

    private void Advance(TimeSpan time)
    {
        _workspace.Clock.Advance(time);
    }

    private async Task WaitForSaveAsync(Guid sessionId)
    {
        for (int attempt = 0; attempt < 200 && (await SavedSecondsAsync(sessionId).ConfigureAwait(true)).Count == 0; attempt++)
        {
            await Task.Delay(25, TestWorkspace.Cancel).ConfigureAwait(true);
        }
    }

    private static async Task WaitForIdleAsync(ActiveWorkoutViewModel active)
    {
        for (int attempt = 0; attempt < 200 && (!active.Timed.IsIdle || active.IsSaving); attempt++)
        {
            await Task.Delay(25, TestWorkspace.Cancel).ConfigureAwait(true);
        }
    }

    private async Task<IReadOnlyList<int>> SavedSecondsAsync(Guid sessionId)
    {
        WorkoutSession session = (await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
        return [.. session.Activities.SelectMany(static activity => activity.Sets).Select(static set => set.Measurement.Duration!.Seconds)];
    }
}
