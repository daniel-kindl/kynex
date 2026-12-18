using System;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

/// <summary>R24: the state machine of a timed set. A manual clock drives it, so each second is exact.</summary>
public sealed class TimedSetTimerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ThreeSeconds = TimeSpan.FromSeconds(3);

    private readonly ManualTimeProvider _clock = new(T0);
    private readonly RecordingTimerCues _cues = new();

    [Fact]
    public void ANewTimerIsIdle()
    {
        TimedSetTimer timer = new(_clock, _cues);

        Assert.Equal(TimedSetState.Idle, timer.State);
        Assert.Null(timer.Result);
    }

    [Fact]
    public void StartBeginsTheLeadInAndItCountsDown()
    {
        TimedSetTimer timer = new(_clock, _cues);

        Assert.True(timer.Start(Minute, ThreeSeconds, countOnPastTarget: false));
        Assert.Equal(TimedSetState.LeadIn, timer.State);
        Assert.Equal(3, timer.LeadInSecondsLeft);

        _clock.Advance(TimeSpan.FromMilliseconds(1200));
        timer.Tick();

        Assert.Equal(TimedSetState.LeadIn, timer.State);
        Assert.Equal(2, timer.LeadInSecondsLeft);
        Assert.Equal(TimeSpan.Zero, timer.Elapsed);
    }

    [Fact]
    public void TheLeadInEndsIntoTheRun()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, ThreeSeconds, countOnPastTarget: false);

        _clock.Advance(ThreeSeconds);
        timer.Tick();

        Assert.Equal(TimedSetState.Running, timer.State);
        Assert.Equal(Minute, timer.Remaining);
    }

    [Fact]
    public void TheTimeAfterALateTickOfTheLeadInCountsIntoTheRun()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, ThreeSeconds, countOnPastTarget: false);

        _clock.Advance(TimeSpan.FromSeconds(5));
        timer.Tick();

        Assert.Equal(TimedSetState.Running, timer.State);
        Assert.Equal(TimeSpan.FromSeconds(2), timer.Elapsed);
    }

    [Fact]
    public void ALeadInOfZeroStartsTheRunAtOnce()
    {
        TimedSetTimer timer = new(_clock, _cues);

        Assert.True(timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false));

        Assert.Equal(TimedSetState.Running, timer.State);
        Assert.DoesNotContain(_cues.Calls, static call => call.StartsWith("lead", StringComparison.Ordinal));
    }

    [Fact]
    public void TheRunCountsDownWithTheRemainingTimeRoundedUp()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false);

        _clock.Advance(TimeSpan.FromMilliseconds(18_800));
        timer.Tick();

        Assert.Equal(TimeSpan.FromMilliseconds(41_200), timer.Remaining);
        Assert.Equal(42, timer.SecondsLeft);
        Assert.Equal(18, timer.WholeSecondsElapsed);
        Assert.Equal(18.8 / 60, timer.Progress, 6);
    }

    [Fact]
    public void ModeAEndsAtTheTargetWithTheTargetTime()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false);

        _clock.Advance(Minute + TimeSpan.FromSeconds(7));
        timer.Tick();

        Assert.Equal(TimedSetState.Done, timer.State);
        Assert.Equal(new TimedSetResult(60, ReachedTarget: true), timer.Result);
        Assert.Equal(1.0, timer.Progress);
    }

    [Fact]
    public void ModeBKeepsCountingPastTheTargetUntilStop()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: true);

        _clock.Advance(Minute);
        timer.Tick();
        Assert.Equal(TimedSetState.Overtime, timer.State);
        Assert.Equal(1.0, timer.Progress);
        Assert.Equal(TimeSpan.Zero, timer.Over);

        _clock.Advance(TimeSpan.FromMilliseconds(12_400));
        timer.Tick();
        Assert.Equal(TimedSetState.Overtime, timer.State);
        Assert.Equal(12, timer.WholeSecondsOver);

        TimedSetResult? result = timer.Stop();

        Assert.Equal(new TimedSetResult(72, ReachedTarget: false), result);
        Assert.Equal(TimedSetState.Done, timer.State);
    }

    [Fact]
    public void StopBeforeTheTargetKeepsTheRealTime()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, ThreeSeconds, countOnPastTarget: false);
        _clock.Advance(ThreeSeconds + TimeSpan.FromMilliseconds(42_900));

        TimedSetResult? result = timer.Stop();

        Assert.Equal(new TimedSetResult(42, ReachedTarget: false), result);
        Assert.Equal(TimedSetState.Done, timer.State);
    }

    [Fact]
    public void StopDuringTheLeadInCancelsAndSavesNothing()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, ThreeSeconds, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Null(timer.Stop());

        Assert.Equal(TimedSetState.Idle, timer.State);
        Assert.Null(timer.Result);
    }

    [Fact]
    public void StopBeforeOneFullSecondSavesNothing()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromMilliseconds(900));

        Assert.Null(timer.Stop());

        Assert.Equal(TimedSetState.Idle, timer.State);
    }

    [Fact]
    public void PauseFreezesTheLeadInAndResumeContinuesIt()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, ThreeSeconds, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(1));

        Assert.True(timer.Pause());
        Assert.Equal(TimedSetState.Paused, timer.State);
        Assert.Equal(TimedSetState.LeadIn, timer.Phase);
        _clock.Advance(TimeSpan.FromMinutes(5));
        timer.Tick();
        Assert.Equal(2, timer.LeadInSecondsLeft);

        Assert.True(timer.Resume());
        Assert.Equal(TimedSetState.LeadIn, timer.State);
        _clock.Advance(TimeSpan.FromSeconds(2));
        timer.Tick();

        Assert.Equal(TimedSetState.Running, timer.State);
        Assert.Equal(TimeSpan.Zero, timer.Elapsed);
    }

    [Fact]
    public void PauseFreezesTheRunAndResumeContinuesIt()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(20));

        Assert.True(timer.Pause());
        _clock.Advance(TimeSpan.FromMinutes(10));
        timer.Tick();
        Assert.Equal(TimeSpan.FromSeconds(20), timer.Elapsed);

        Assert.True(timer.Resume());
        _clock.Advance(TimeSpan.FromSeconds(10));
        timer.Tick();

        Assert.Equal(TimedSetState.Running, timer.State);
        Assert.Equal(TimeSpan.FromSeconds(30), timer.Elapsed);
    }

    [Fact]
    public void PauseInOvertimeResumesInOvertime()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: true);
        _clock.Advance(Minute + TimeSpan.FromSeconds(5));
        timer.Tick();

        Assert.True(timer.Pause());
        Assert.Equal(TimedSetState.Overtime, timer.Phase);
        _clock.Advance(TimeSpan.FromMinutes(3));
        Assert.True(timer.Resume());

        Assert.Equal(TimedSetState.Overtime, timer.State);
        Assert.Equal(TimeSpan.FromSeconds(5), timer.Over);
    }

    [Fact]
    public void StopWhilePausedSavesTheTimeBeforeThePause()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(25));
        _ = timer.Pause();
        _clock.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(new TimedSetResult(25, ReachedTarget: false), timer.Stop());
    }

    [Fact]
    public void ThePauseOfTheRunCannotEndTheSetAtTheTarget()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(59));
        _ = timer.Pause();
        _clock.Advance(TimeSpan.FromMinutes(2));
        timer.Tick();

        Assert.Equal(TimedSetState.Paused, timer.State);
        Assert.Null(timer.Result);
    }

    [Fact]
    public void PauseAndResumeNeedARunningTimer()
    {
        TimedSetTimer timer = new(_clock, _cues);

        Assert.False(timer.Pause());
        Assert.False(timer.Resume());
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false);
        Assert.False(timer.Resume());
        Assert.True(timer.Pause());
        Assert.False(timer.Pause());
    }

    [Fact]
    public void StartIsRefusedWhileATimerRunsAndAfterResetItWorksAgain()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false);

        Assert.False(timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false));
        _clock.Advance(Minute);
        timer.Tick();
        Assert.Equal(TimedSetState.Done, timer.State);

        timer.Reset();
        Assert.Equal(TimedSetState.Idle, timer.State);
        Assert.Null(timer.Result);
        Assert.True(timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false));
    }

    [Fact]
    public void AStartWithoutATimeIsRefused()
    {
        TimedSetTimer timer = new(_clock, _cues);

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => timer.Start(TimeSpan.Zero, ThreeSeconds, countOnPastTarget: false));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => timer.Start(Minute, TimeSpan.FromSeconds(-1), countOnPastTarget: false));
    }

    [Fact]
    public void TheCuesFollowTheLeadInTheLastThreeSecondsAndTheEnd()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(TimeSpan.FromSeconds(5), ThreeSeconds, countOnPastTarget: false);

        for (int second = 0; second < 9; second++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            timer.Tick();
        }

        Assert.Equal(["lead3", "lead2", "lead1", "count3", "count2", "count1", "finished"], _cues.Calls);
    }

    [Fact]
    public void TheCuesDoNotRepeatOnTicksInsideOneSecond()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(TimeSpan.FromSeconds(10), TimeSpan.Zero, countOnPastTarget: false);

        _clock.Advance(TimeSpan.FromMilliseconds(7_200));
        timer.Tick();
        timer.Tick();
        _clock.Advance(TimeSpan.FromMilliseconds(100));
        timer.Tick();

        Assert.Equal(["count3"], _cues.Calls);
    }

    [Fact]
    public void ModeBSignalsTheTargetOnceAndThenOnlyCounts()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(TimeSpan.FromSeconds(2), TimeSpan.Zero, countOnPastTarget: true);

        for (int second = 0; second < 6; second++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            timer.Tick();
        }

        Assert.Equal(["count2", "count1", "finished"], _cues.Calls);
    }

    [Fact]
    public void APausedTimerSignalsNothing()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(TimeSpan.FromSeconds(10), TimeSpan.Zero, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(6));
        _ = timer.Pause();
        _cues.Calls.Clear();

        _clock.Advance(TimeSpan.FromMinutes(1));
        timer.Tick();

        Assert.Empty(_cues.Calls);
    }

    [Fact]
    public void AnOverlongRunSavesAtMostOneDay()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: true);
        _clock.Advance(TimeSpan.FromDays(2));
        timer.Tick();

        Assert.Equal(new TimedSetResult(86_400, ReachedTarget: false), timer.Stop());
    }

    [Fact]
    public void TheNoOpCuesDoNothing()
    {
        NoTimerCues cues = NoTimerCues.Instance;

        cues.LeadInTick(3);
        cues.CountdownTick(1);
        cues.Finished();
        cues.RestFinished();

        Assert.Same(NoTimerCues.Instance, cues);
    }

    [Fact]
    public void AWallClockStepForwardDuringTheRunAddsNoTime()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(10));

        _clock.MoveWallClock(TimeSpan.FromHours(1));
        timer.Tick();

        Assert.Equal(TimedSetState.Running, timer.State);
        Assert.Equal(TimeSpan.FromSeconds(10), timer.Elapsed);
    }

    [Fact]
    public void AWallClockStepBackDuringTheRunLosesNoTime()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, TimeSpan.Zero, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(10));
        timer.Tick();

        _clock.MoveWallClock(TimeSpan.FromHours(-1));
        _clock.Advance(TimeSpan.FromSeconds(5));
        timer.Tick();

        Assert.Equal(TimeSpan.FromSeconds(15), timer.Elapsed);
    }

    [Fact]
    public void AWallClockStepDuringTheLeadInAndAPauseChangesNothing()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(Minute, ThreeSeconds, countOnPastTarget: false);

        _clock.MoveWallClock(TimeSpan.FromHours(2));
        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(timer.Pause());
        _clock.MoveWallClock(TimeSpan.FromHours(-5));
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.True(timer.Resume());
        _clock.Advance(TimeSpan.FromSeconds(2));
        timer.Tick();

        Assert.Equal(TimedSetState.Running, timer.State);
        Assert.Equal(TimeSpan.Zero, timer.Elapsed);
    }
}
