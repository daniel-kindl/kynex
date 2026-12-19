using System;

namespace Kynex.Core.Training;

/// <summary>
/// Decides which cue of a timer falls due. It owns no clock: a timer or a watcher tells it what it sees, and it gives each cue at
/// most once for a run. A late observation skips the ticks that are past, but still gives the end once. The pause and the
/// setting Off give nothing. The timed set (R24) and the rest (R6) share one set of rules: ticks at three, two and one second
/// before the end, then the end.
/// </summary>
/// <param name="cues">The signals, or null for none.</param>
/// <param name="preference">The setting Timer alerts, or null for always on.</param>
public sealed class TimerCueScheduler(ITimerCues? cues, TimerAlertPreference? preference = null)
{
    private const int TICK_SECONDS = 3;
    private const int STALE_REST_SECONDS = 10;

    private readonly ITimerCues _cues = cues ?? NoTimerCues.Instance;
    private int _lastLeadInTick = int.MaxValue;
    private int _lastCountdownTick = int.MaxValue;
    private bool _finished;
    private DateTimeOffset? _restRun;
    private int _lastRestTick = int.MaxValue;
    private bool _restRunning;
    private bool _restFinished;

    private bool IsOff => preference?.Mode == TimerAlertMode.Off;

    /// <summary>Gets the time until the time left crosses the next whole second of the last three, or the end.</summary>
    /// <param name="left">The time that is left. A value above three seconds is due when three seconds are left.</param>
    /// <returns>The time to wait. Never more than the time left.</returns>
    public static TimeSpan UntilNextCue(TimeSpan left)
    {
        if (left <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        // Whole ticks, not floating point, so a due time never misses its boundary by a tick.
        long whole = (left.Ticks + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond;
        long next = left.Ticks > TICK_SECONDS * TimeSpan.TicksPerSecond ? TICK_SECONDS : whole - 1;
        return TimeSpan.FromTicks(left.Ticks - (next * TimeSpan.TicksPerSecond));
    }

    /// <summary>Forgets the cues of the last timed set. A new set gives each cue again.</summary>
    public void ResetTimedSet()
    {
        _lastLeadInTick = int.MaxValue;
        _lastCountdownTick = int.MaxValue;
        _finished = false;
    }

    /// <summary>Gives the cues of a timed set that fall due.</summary>
    /// <param name="state">The state of the timer. A pause and the idle state give nothing.</param>
    /// <param name="leadInSecondsLeft">The whole seconds of the lead-in that are left, rounded up.</param>
    /// <param name="secondsLeft">The whole seconds to the target, rounded up.</param>
    /// <param name="reachedTarget">True when the set ended at its target.</param>
    public void ObserveTimedSet(TimedSetState state, int leadInSecondsLeft, int secondsLeft, bool reachedTarget)
    {
        if (state == TimedSetState.LeadIn && leadInSecondsLeft is >= 1 and <= TICK_SECONDS && leadInSecondsLeft < _lastLeadInTick)
        {
            _lastLeadInTick = leadInSecondsLeft;
            if (!IsOff)
            {
                _cues.LeadInTick(leadInSecondsLeft);
            }
        }

        if (state == TimedSetState.Running && secondsLeft is >= 1 and <= TICK_SECONDS && secondsLeft < _lastCountdownTick)
        {
            _lastCountdownTick = secondsLeft;
            if (!IsOff)
            {
                _cues.CountdownTick(secondsLeft);
            }
        }

        if (!_finished && (state == TimedSetState.Overtime || (state == TimedSetState.Done && reachedTarget)))
        {
            _finished = true;
            if (!IsOff)
            {
                _cues.Finished();
            }
        }
    }

    /// <summary>Gives the cues of a rest that fall due. A rest that is over when it is first seen gives nothing.</summary>
    /// <param name="remaining">The time that is left, or null when no rest runs.</param>
    /// <param name="run">The start of the rest, which tells one rest from the next.</param>
    /// <param name="overrun">The time past the end of a rest that is over. An end that is more than 10 s old is stale, and a late alert for it is noise, so it gives none.</param>
    public void ObserveRest(TimeSpan? remaining, DateTimeOffset run, TimeSpan overrun = default)
    {
        if (remaining is not { } left)
        {
            ResetRest();
            return;
        }

        if (_restRun != run)
        {
            ResetRest();
            _restRun = run;
        }

        if (left > TimeSpan.Zero)
        {
            ObserveRunningRest(left);
            return;
        }

        if (_restRunning && !_restFinished)
        {
            _restFinished = true;
            _restRunning = false;
            if (!IsOff && overrun <= TimeSpan.FromSeconds(STALE_REST_SECONDS))
            {
                _cues.RestFinished();
            }
        }
    }

    private void ObserveRunningRest(TimeSpan left)
    {
        _restRunning = true;
        int seconds = (int)Math.Ceiling(left.TotalSeconds);
        if (seconds > TICK_SECONDS)
        {
            // The end moved away: an added rest arms the ticks and the end again.
            (_lastRestTick, _restFinished) = (int.MaxValue, false);
            return;
        }

        if (seconds < _lastRestTick)
        {
            _lastRestTick = seconds;
            if (!IsOff)
            {
                _cues.CountdownTick(seconds);
            }
        }
    }

    private void ResetRest()
    {
        (_restRun, _lastRestTick, _restRunning, _restFinished) = (null, int.MaxValue, false, false);
    }
}
