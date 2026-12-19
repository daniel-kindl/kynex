using System;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

/// <summary>R6, R24: the cues of a timed set and of a rest. A manual clock drives the timer, so each second is exact.</summary>
public sealed class TimerCueSchedulerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset RestStart = new(2026, 12, 5, 18, 5, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _clock = new(T0);
    private readonly RecordingTimerCues _cues = new();
    private readonly TimerAlertPreference _alerts = new();

    [Theory]
    [InlineData(0, new string[] { })]
    [InlineData(3, new[] { "lead3", "lead2", "lead1" })]
    [InlineData(5, new[] { "lead3", "lead2", "lead1" })]
    [InlineData(10, new[] { "lead3", "lead2", "lead1" })]
    public void TheLeadInTicksOnlyTheLastThreeSeconds(int leadInSeconds, string[] expected)
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(leadInSeconds), countOnPastTarget: false);

        for (int second = 0; second < leadInSeconds; second++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            timer.Tick();
        }

        Assert.Equal(string.Join(',', expected), string.Join(',', _cues.Calls));
    }

    [Fact]
    public void ALateTickAfterALongSleepSkipsThePastTicksButSignalsTheTargetOnce()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(TimeSpan.FromSeconds(30), TimeSpan.Zero, countOnPastTarget: false);

        _clock.Advance(TimeSpan.FromMinutes(5));
        timer.Tick();
        timer.Tick();

        Assert.Equal(["finished"], _cues.Calls);
    }

    [Fact]
    public void ALateTickInTheOvertimeModeSignalsTheTargetOnce()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(TimeSpan.FromSeconds(30), TimeSpan.Zero, countOnPastTarget: true);

        _clock.Advance(TimeSpan.FromMinutes(5));
        timer.Tick();
        _clock.Advance(TimeSpan.FromMinutes(5));
        timer.Tick();

        Assert.Equal(["finished"], _cues.Calls);
    }

    [Fact]
    public void ANewRunSignalsAgain()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(TimeSpan.FromSeconds(2), TimeSpan.Zero, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(5));
        timer.Tick();
        _ = timer.Start(TimeSpan.FromSeconds(2), TimeSpan.Zero, countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(5));
        timer.Tick();

        Assert.Equal(["count2", "finished", "count2", "finished"], _cues.Calls);
    }

    [Fact]
    public void ThePauseStopsTheLeadInCues()
    {
        TimedSetTimer timer = new(_clock, _cues);
        _ = timer.Start(TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(10), countOnPastTarget: false);
        _clock.Advance(TimeSpan.FromSeconds(8));
        _ = timer.Pause();
        _cues.Calls.Clear();

        _clock.Advance(TimeSpan.FromMinutes(1));
        timer.Tick();

        Assert.Empty(_cues.Calls);
    }

    [Theory]
    [InlineData(TimerAlertMode.SoundAndVibration, 7)]
    [InlineData(TimerAlertMode.Vibration, 7)]
    [InlineData(TimerAlertMode.Off, 0)]
    public void OffSignalsNothingAndTheOtherLevelsSignalEverything(TimerAlertMode mode, int expectedCalls)
    {
        _alerts.Mode = mode;
        TimedSetTimer timer = new(_clock, _cues, _alerts);
        _ = timer.Start(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(3), countOnPastTarget: false);

        for (int second = 0; second < 9; second++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            timer.Tick();
        }

        Assert.Equal(expectedCalls, _cues.Calls.Count);
    }

    [Fact]
    public void TheSettingCountsAtTheTimeOfTheCue()
    {
        TimedSetTimer timer = new(_clock, _cues, _alerts);
        _ = timer.Start(TimeSpan.FromSeconds(10), TimeSpan.Zero, countOnPastTarget: false);
        _alerts.Mode = TimerAlertMode.Off;
        _clock.Advance(TimeSpan.FromSeconds(8));
        timer.Tick();
        _alerts.Mode = TimerAlertMode.SoundAndVibration;
        _clock.Advance(TimeSpan.FromSeconds(2));
        timer.Tick();

        Assert.Equal(["finished"], _cues.Calls);
    }

    [Fact]
    public void ARestTicksTheLastThreeSecondsAndThenEnds()
    {
        TimerCueScheduler scheduler = new(_cues);

        for (int left = 6; left >= 0; left--)
        {
            scheduler.ObserveRest(TimeSpan.FromSeconds(left), RestStart);
        }

        Assert.Equal(["count3", "count2", "count1", "rest"], _cues.Calls);
    }

    [Fact]
    public void ARestDoesNotRepeatACueOnTwoObservationsOfOneSecond()
    {
        TimerCueScheduler scheduler = new(_cues);

        scheduler.ObserveRest(TimeSpan.FromMilliseconds(2_900), RestStart);
        scheduler.ObserveRest(TimeSpan.FromMilliseconds(2_500), RestStart);
        scheduler.ObserveRest(TimeSpan.Zero, RestStart);
        scheduler.ObserveRest(TimeSpan.Zero, RestStart);

        Assert.Equal(["count3", "rest"], _cues.Calls);
    }

    [Fact]
    public void ALateRestObservationSignalsTheEndOnceAndSkipsTheTicks()
    {
        TimerCueScheduler scheduler = new(_cues);
        scheduler.ObserveRest(TimeSpan.FromSeconds(60), RestStart);

        scheduler.ObserveRest(TimeSpan.Zero, RestStart);
        scheduler.ObserveRest(TimeSpan.Zero, RestStart);

        Assert.Equal(["rest"], _cues.Calls);
    }

    [Fact]
    public void ARestThatEndedMoreThanTenSecondsAgoGivesNoLateAlert()
    {
        TimerCueScheduler scheduler = new(_cues);
        scheduler.ObserveRest(TimeSpan.FromSeconds(60), RestStart);

        scheduler.ObserveRest(TimeSpan.Zero, RestStart, TimeSpan.FromSeconds(11));
        scheduler.ObserveRest(TimeSpan.Zero, RestStart, TimeSpan.FromSeconds(12));

        Assert.Empty(_cues.Calls);
    }

    [Fact]
    public void ARestThatEndedTenSecondsAgoStillGivesItsEndAlertOnce()
    {
        TimerCueScheduler scheduler = new(_cues);
        scheduler.ObserveRest(TimeSpan.FromSeconds(60), RestStart);

        scheduler.ObserveRest(TimeSpan.Zero, RestStart, TimeSpan.FromSeconds(10));
        scheduler.ObserveRest(TimeSpan.Zero, RestStart, TimeSpan.FromSeconds(11));

        Assert.Equal(["rest"], _cues.Calls);
    }

    [Fact]
    public void ARestThatWasOverWhenFirstSeenDoesNotSignal()
    {
        TimerCueScheduler scheduler = new(_cues);

        scheduler.ObserveRest(TimeSpan.Zero, RestStart);

        Assert.Empty(_cues.Calls);
    }

    [Fact]
    public void ASkippedRestSignalsNothing()
    {
        TimerCueScheduler scheduler = new(_cues);
        scheduler.ObserveRest(TimeSpan.FromSeconds(2), RestStart);
        _cues.Calls.Clear();

        scheduler.ObserveRest(remaining: null, RestStart);
        scheduler.ObserveRest(remaining: null, RestStart);

        Assert.Empty(_cues.Calls);
    }

    [Fact]
    public void APausedRestThatStaysAtOneTimeSignalsNothingNew()
    {
        TimerCueScheduler scheduler = new(_cues);
        scheduler.ObserveRest(TimeSpan.FromSeconds(2), RestStart);
        _cues.Calls.Clear();

        scheduler.ObserveRest(TimeSpan.FromSeconds(2), RestStart);
        scheduler.ObserveRest(TimeSpan.FromSeconds(2), RestStart);

        Assert.Empty(_cues.Calls);
    }

    [Fact]
    public void AnAdjustmentPastThreeSecondsArmsTheCuesForTheNewEnd()
    {
        TimerCueScheduler scheduler = new(_cues);
        scheduler.ObserveRest(TimeSpan.FromSeconds(2), RestStart);
        scheduler.ObserveRest(TimeSpan.FromSeconds(17), RestStart);
        _cues.Calls.Clear();

        scheduler.ObserveRest(TimeSpan.FromSeconds(3), RestStart);
        scheduler.ObserveRest(TimeSpan.Zero, RestStart);

        Assert.Equal(["count3", "rest"], _cues.Calls);
    }

    [Fact]
    public void ANewRestSignalsAgain()
    {
        TimerCueScheduler scheduler = new(_cues);
        scheduler.ObserveRest(TimeSpan.FromSeconds(1), RestStart);
        scheduler.ObserveRest(TimeSpan.Zero, RestStart);
        _cues.Calls.Clear();

        scheduler.ObserveRest(TimeSpan.FromSeconds(2), RestStart.AddMinutes(5));
        scheduler.ObserveRest(TimeSpan.Zero, RestStart.AddMinutes(5));

        Assert.Equal(["count2", "rest"], _cues.Calls);
    }

    [Fact]
    public void TheRestHonoursTheOffSetting()
    {
        _alerts.Mode = TimerAlertMode.Off;
        TimerCueScheduler scheduler = new(_cues, _alerts);

        scheduler.ObserveRest(TimeSpan.FromSeconds(3), RestStart);
        scheduler.ObserveRest(TimeSpan.Zero, RestStart);

        Assert.Empty(_cues.Calls);
    }

    [Theory]
    [InlineData(10_000, 7_000)]
    [InlineData(3_000, 1_000)]
    [InlineData(2_400, 400)]
    [InlineData(1_000, 1_000)]
    [InlineData(300, 300)]
    public void TheNextCueIsDueWhenTheTimeLeftCrossesTheNextWholeSecondUnderFour(int leftMilliseconds, int dueMilliseconds)
    {
        Assert.Equal(TimeSpan.FromMilliseconds(dueMilliseconds), TimerCueScheduler.UntilNextCue(TimeSpan.FromMilliseconds(leftMilliseconds)));
    }

    [Fact]
    public void TheTimedSetKnowsWhenItsNextCueIsDue()
    {
        TimedSetTimer timer = new(_clock, _cues);
        Assert.Null(timer.UntilNextCue);

        _ = timer.Start(TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(5), countOnPastTarget: true);
        Assert.Equal(TimeSpan.FromSeconds(2), timer.UntilNextCue);

        _clock.Advance(TimeSpan.FromSeconds(5));
        timer.Tick();
        Assert.Equal(TimeSpan.FromSeconds(17), timer.UntilNextCue);

        _clock.Advance(TimeSpan.FromSeconds(30));
        timer.Tick();
        Assert.Null(timer.UntilNextCue);
    }
}
