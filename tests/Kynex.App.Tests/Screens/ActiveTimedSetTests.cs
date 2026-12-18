using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>R24 (UI): a timed set starts with a lead-in, counts down in a ring, saves at the target or at Stop, pauses with the workout and says so when a process ended during it.</summary>
public sealed class ActiveTimedSetTests : IDisposable
{
    private static readonly Guid s_plank = BuiltInIds.Of("plank");
    private static readonly Guid s_carry = BuiltInIds.Of("farmers-carry");

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task StartShowsTheLeadInAndThenTheRunWithTheStopButton()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        Assert.True(active.Timed.ShowsStart);
        Assert.Equal("Start set 1 · 0:10", active.Timed.StartLabel);
        Assert.True(active.Entry.ShowDurationInput);

        await active.Timed.StartCommand.ExecuteAsync();

        Assert.True(active.Timed.IsLeadIn);
        Assert.True(active.Timed.ShowsCancel);
        Assert.Equal("3", active.Timed.BigText);
        Assert.Equal("Get ready", active.Timed.CaptionText);
        Assert.Equal("Cancel set 1", active.Timed.CancelLabel);
        Assert.False(active.Entry.ShowDurationInput);

        Advance(active, 3);

        Assert.True(active.Timed.ShowsStop);
        Assert.Equal("Stop set 1", active.Timed.StopLabel);
        Assert.Equal("0:10", active.Timed.BigText);
        Assert.Equal("10 seconds left", active.Timed.RingName);
        Assert.Equal("left", active.Timed.CaptionText);
        Assert.False(active.Timed.ShowsStart);
    }

    [Fact]
    public async Task TheRingFillsWithTheTimeThatPassed()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(active, 3 + 5);

        Assert.Equal(0.5, active.Timed.Progress, precision: 3);
        Assert.Equal("0:05", active.Timed.BigText);
    }

    [Fact]
    public async Task ATimedSetSavesItselfAtTheTargetAndStartsTheRest()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        await active.Timed.StartCommand.ExecuteAsync();

        Advance(active, 3 + 10);
        await WaitForIdleAsync(active);

        Assert.Equal([10], await SavedSecondsAsync(active));
        Assert.True(active.IsRestRunning);
        Assert.True(active.Timed.ShowsStart);
        Assert.Null(await _workspace.Services.TimedSets.FindMarkerAsync(active.SessionId, TestWorkspace.Cancel));
    }

    [Fact]
    public async Task AnExerciseThatCountsOnPastTheTargetSavesTheRealTimeAtStop()
    {
        _ = await _workspace.Services.TimedSets.SetOvertimeAsync(s_plank, countsOn: true, TestWorkspace.Cancel);
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        await active.Timed.StartCommand.ExecuteAsync();

        Advance(active, 3 + 10 + 12);

        Assert.True(active.Timed.IsOvertime);
        Assert.True(active.Timed.ShowsStop);
        Assert.Equal("+0:12", active.Timed.BigText);
        Assert.Equal("12 seconds over", active.Timed.RingName);
        Assert.Equal("0:22 held", active.Timed.HeldText);
        Assert.Equal(1, active.Timed.Progress);
        Assert.Empty(await SavedSecondsAsync(active));

        await active.Timed.StopCommand.ExecuteAsync();

        Assert.Equal([22], await SavedSecondsAsync(active));
        Assert.True(active.Timed.ShowsStart);
    }

    [Fact]
    public async Task StopBeforeTheTargetSavesTheRealTime()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(active, 3 + 7);

        await active.Timed.StopCommand.ExecuteAsync();

        Assert.Equal([7], await SavedSecondsAsync(active));
        Assert.True(active.IsRestRunning);
    }

    [Fact]
    public async Task CancelInTheLeadInSavesNothingAndClearsTheMarker()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(active, 1);

        await active.Timed.StopCommand.ExecuteAsync();

        Assert.Empty(await SavedSecondsAsync(active));
        Assert.True(active.Timed.ShowsStart);
        Assert.Null(await _workspace.Services.TimedSets.FindMarkerAsync(active.SessionId, TestWorkspace.Cancel));
    }

    [Fact]
    public async Task AZeroLeadInStartsTheRunAtOnce()
    {
        await _workspace.Services.Settings.SetLeadInAsync(TimeSpan.Zero, TestWorkspace.Cancel);
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");

        await active.Timed.StartCommand.ExecuteAsync();

        Assert.True(active.Timed.ShowsStop);
        Assert.Equal("0:10", active.Timed.BigText);
    }

    [Fact]
    public async Task ThePauseOfTheWorkoutFreezesTheTimerAndResumeContinuesIt()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(active, 3 + 10);
        Assert.Equal("0:20", active.Timed.BigText);

        await active.PauseCommand.ExecuteAsync();
        Advance(active, 60);

        Assert.Equal(TimedSetState.Paused, active.Timed.Timer.State);
        Assert.Equal("0:20", active.Timed.BigText);
        Assert.Equal("Paused", active.Timed.CaptionText);

        await active.ResumeCommand.ExecuteAsync();
        Advance(active, 5);

        Assert.Equal("0:15", active.Timed.BigText);
        Assert.Equal("left", active.Timed.CaptionText);
    }

    [Fact]
    public async Task ThePauseFreezesTheLeadInToo()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(active, 1);

        await active.PauseCommand.ExecuteAsync();
        Advance(active, 30);
        await active.ResumeCommand.ExecuteAsync();

        Assert.True(active.Timed.IsLeadIn);
        Assert.Equal("2", active.Timed.BigText);
    }

    [Fact]
    public async Task AProcessThatEndedDuringATimedSetSavesNothingAndSaysSoOnce()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:30");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(active, 3 + 10);
        Guid sessionId = active.SessionId;

        _workspace.Restart();
        ActiveWorkoutViewModel reopened = await OpenAsync(sessionId);

        Assert.Equal("Set 1 was not saved", reopened.Timed.Notice);
        Assert.True(reopened.Timed.HasNotice);
        Assert.True(reopened.Timed.ShowsStart);
        Assert.Empty(await SavedSecondsAsync(reopened));

        await reopened.Timed.DismissNoticeCommand.ExecuteAsync();
        Assert.False(reopened.Timed.HasNotice);

        ActiveWorkoutViewModel again = await OpenAsync(sessionId);
        Assert.False(again.Timed.HasNotice);
    }

    [Fact]
    public async Task ASetThatSavedLeavesNoMessageForTheNextProcess()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(active, 3 + 4);
        await active.Timed.StopCommand.ExecuteAsync();
        Guid sessionId = active.SessionId;

        _workspace.Restart();
        ActiveWorkoutViewModel reopened = await OpenAsync(sessionId);

        Assert.False(reopened.Timed.HasNotice);
    }

    [Fact]
    public async Task TheWeightLocksWhileTheTimerRunsAndTheSetKeepsIt()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_carry, "0:10");
        active.Entry.WeightText = "24";
        Assert.False(active.Entry.IsLocked);

        await active.Timed.StartCommand.ExecuteAsync();
        Assert.True(active.Entry.IsLocked);

        Advance(active, 3 + 10);
        await WaitForIdleAsync(active);

        Assert.False(active.Entry.IsLocked);
        WorkoutSession session = (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel))!;
        WorkingSet set = Assert.Single(session.Activities.Single().Sets);
        Assert.Equal(24m, set.Measurement.Weight!.Kilograms);
        Assert.Equal(10, set.Measurement.Duration!.Seconds);
    }

    [Fact]
    public async Task WhileTheTimerRunsNoOtherSetIsLoggedAndNoOtherActivityIsSelected()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:30");
        await active.AddExerciseAsync(TestWorkspace.Squat);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        active.Entry.DurationText = "0:30";
        await active.Timed.StartCommand.ExecuteAsync();

        Assert.False(active.CompleteSetCommand.CanExecute(parameter: null));
        Assert.False(active.Activities[1].SelectCommand.CanExecute(parameter: null));
        Assert.False(active.Timed.StartCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task ATimedSetOfAnotherKindOfExerciseShowsNoTimerButtons()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, "0:10");

        Assert.False(active.Timed.ShowsStart);
        Assert.True(active.Timed.ShowsComplete);
        Assert.True(active.ShowsCompleteSet);
        Assert.False(active.Timed.ShowsManual);
    }

    [Fact]
    public async Task ATimedSetCanStillBeLoggedByHandWithoutTheTimer()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:45");
        Assert.True(active.Timed.ShowsManual);

        await active.CompleteSetCommand.ExecuteAsync();

        Assert.Equal([45], await SavedSecondsAsync(active));
    }

    [Fact]
    public async Task TheNextSetOffersTheTargetAndTheTimerStartsAgain()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        await active.Timed.StartCommand.ExecuteAsync();
        Advance(active, 3 + 10);
        await WaitForIdleAsync(active);

        Assert.Equal("0:10", active.Entry.DurationText);
        Assert.Equal("Start set 2 · 0:10", active.Timed.StartLabel);
    }

    [Fact]
    public async Task AStartThatTheStoreRejectsRunsNoTimer()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        _workspace.Sessions.FailUpdates = true;

        await active.Timed.StartCommand.ExecuteAsync();

        Assert.True(active.Timed.IsIdle);
        Assert.True(active.HasStatus);
    }

    [Fact]
    public async Task AnInvalidTargetIsRejectedAtTheInput()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        active.Entry.DurationText = "abc";

        await active.Timed.StartCommand.ExecuteAsync();

        Assert.True(active.Timed.IsIdle);
        Assert.True(active.HasInputStatus);
    }

    [Fact]
    public async Task TheCuesFollowTheLeadInTheCountdownAndTheEnd()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        await active.Timed.StartCommand.ExecuteAsync();

        Advance(active, 3 + 10);
        await WaitForIdleAsync(active);

        Assert.Equal(1, Count("finished"));
        Assert.Equal(1, Count("lead3"));
        Assert.Equal(1, Count("count3"));
        Assert.True(_workspace.Cues.Calls.FindIndex(static call => string.Equals(call, "finished", StringComparison.Ordinal)) > _workspace.Cues.Calls.FindIndex(static call => string.Equals(call, "count1", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task TheEndOfTheRestSignalsOnceAfterTheRestRan()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        await active.CompleteSetCommand.ExecuteAsync();
        Assert.Equal(0, Count("rest"));

        _workspace.Clock.Advance(TimeSpan.FromSeconds(100));
        active.Tick();
        active.Tick();

        Assert.Equal(1, Count("rest"));
    }

    [Fact]
    public async Task AScreenThatOpensAfterTheRestEndedDoesNotSignalIt()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(s_plank, "0:10");
        await active.CompleteSetCommand.ExecuteAsync();
        Guid sessionId = active.SessionId;
        _workspace.Clock.Advance(TimeSpan.FromMinutes(20));

        ActiveWorkoutViewModel reopened = await OpenAsync(sessionId);
        reopened.Tick();

        Assert.Equal(0, Count("rest"));
    }

    private async Task<ActiveWorkoutViewModel> StartWithAsync(Guid exercise, string target)
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(exercise).ConfigureAwait(false);
        active.Entry.WeightText = active.Entry.ShowWeight ? "20" : string.Empty;
        active.Entry.RepsText = active.Entry.ShowReps ? "5" : string.Empty;
        active.Entry.DurationText = active.Entry.ShowDuration ? target : string.Empty;
        return active;
    }

    private async Task<ActiveWorkoutViewModel> OpenAsync(Guid sessionId)
    {
        Navigator navigator = new();
        ActiveWorkoutViewModel active = new(_workspace.Context(navigator), sessionId);
        await active.ActivateAsync().ConfigureAwait(false);
        return active;
    }

    private int Count(string cue)
    {
        return _workspace.Cues.Calls.Count(call => string.Equals(call, cue, StringComparison.Ordinal));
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

    private async Task<IReadOnlyList<int>> SavedSecondsAsync(ActiveWorkoutViewModel active)
    {
        WorkoutSession session = (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
        return [.. session.Activities.SelectMany(static activity => activity.Sets).Select(static set => set.Measurement.Duration!.Seconds)];
    }
}
