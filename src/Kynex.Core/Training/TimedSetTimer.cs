using System;

namespace Kynex.Core.Training;

/// <summary>
/// The timer of one timed set (R24), a state machine that an injected clock drives. A lead-in counts down, then the run
/// counts down to the target. At the target the set ends with the target time, or with counting on it goes into overtime until
/// Stop. Pause freezes the lead-in and the run. The timer keeps only the time that it measured, so the host stores nothing
/// per second (R6). It reads the clock in <see cref="Tick"/> and in each command, so a late tick loses no time.
/// </summary>
public sealed class TimedSetTimer
{
    private const int MAXIMUM_SECONDS = 86_400;
    private const int COUNTDOWN_SECONDS = 3;

    private readonly TimeProvider _clock;
    private readonly ITimerCues _cues;
    private long _last;
    private TimeSpan _leadInLeft;
    private TimedSetState _pausedFrom;
    private int _lastLeadInCue;
    private int _lastCountdownCue;

    /// <summary>Initializes a new instance of the <see cref="TimedSetTimer"/> class.</summary>
    /// <param name="clock">The clock. The timer reads only its monotonic timestamp, never the wall clock.</param>
    /// <param name="cues">The signals, or null for none.</param>
    public TimedSetTimer(TimeProvider clock, ITimerCues? cues = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
        _cues = cues ?? NoTimerCues.Instance;
    }

    /// <summary>Gets the state of the timer.</summary>
    public TimedSetState State { get; private set; }

    /// <summary>Gets the state without the pause: the state that a pause froze, or the state itself.</summary>
    public TimedSetState Phase => State == TimedSetState.Paused ? _pausedFrom : State;

    /// <summary>Gets the target time of the set.</summary>
    public TimeSpan Target { get; private set; }

    /// <summary>Gets a value indicating whether the set counts on past the target until Stop.</summary>
    public bool CountsOnPastTarget { get; private set; }

    /// <summary>Gets the time of the run so far, without the lead-in and the pauses.</summary>
    public TimeSpan Elapsed { get; private set; }

    /// <summary>Gets the time to the target, never below zero.</summary>
    public TimeSpan Remaining => Target > Elapsed ? Target - Elapsed : TimeSpan.Zero;

    /// <summary>Gets the time past the target, never below zero.</summary>
    public TimeSpan Over => Elapsed > Target ? Elapsed - Target : TimeSpan.Zero;

    /// <summary>Gets the whole seconds to the target, rounded up, as the screen shows them.</summary>
    public int SecondsLeft => (int)Math.Ceiling(Remaining.TotalSeconds);

    /// <summary>Gets the whole seconds of the run, rounded down.</summary>
    public int WholeSecondsElapsed => (int)Math.Floor(Elapsed.TotalSeconds);

    /// <summary>Gets the whole seconds past the target, rounded down.</summary>
    public int WholeSecondsOver => (int)Math.Floor(Over.TotalSeconds);

    /// <summary>Gets the whole seconds of the lead-in that are left, rounded up.</summary>
    public int LeadInSecondsLeft => (int)Math.Ceiling(_leadInLeft.TotalSeconds);

    /// <summary>Gets the share of the target that the run passed, from 0 to 1. It is 0 in the lead-in and 1 from the target on.</summary>
    public double Progress => Target > TimeSpan.Zero ? Math.Clamp(Elapsed / Target, 0, 1) : 0;

    /// <summary>Gets the result of the set that ended, or null while the timer is not done.</summary>
    public TimedSetResult? Result { get; private set; }

    /// <summary>Starts the lead-in, or the run when the lead-in is zero. It does nothing while a timer runs.</summary>
    /// <param name="target">The target time.</param>
    /// <param name="leadIn">The lead-in. Zero starts the run at once.</param>
    /// <param name="countOnPastTarget">True to count on past the target until Stop, false to end at the target.</param>
    /// <returns>True when the timer started. False when it is not idle or done.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The target is not positive, or the lead-in is negative.</exception>
    public bool Start(TimeSpan target, TimeSpan leadIn, bool countOnPastTarget)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(target, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(leadIn, TimeSpan.Zero);
        if (State is not (TimedSetState.Idle or TimedSetState.Done))
        {
            return false;
        }

        Reset();
        Target = target;
        CountsOnPastTarget = countOnPastTarget;
        _leadInLeft = leadIn;
        _last = _clock.GetTimestamp();
        State = leadIn > TimeSpan.Zero ? TimedSetState.LeadIn : TimedSetState.Running;
        Signal();
        return true;
    }

    /// <summary>Moves the timer to the time of the clock and gives the signals that fall due.</summary>
    public void Tick()
    {
        Advance();
        Signal();
    }

    /// <summary>Freezes the lead-in or the run.</summary>
    /// <returns>True when the timer paused. False when it is not in the lead-in, the run or the overtime.</returns>
    public bool Pause()
    {
        if (State is not (TimedSetState.LeadIn or TimedSetState.Running or TimedSetState.Overtime))
        {
            return false;
        }

        Tick();
        if (State is not (TimedSetState.LeadIn or TimedSetState.Running or TimedSetState.Overtime))
        {
            return false;
        }

        _pausedFrom = State;
        State = TimedSetState.Paused;
        return true;
    }

    /// <summary>Continues a paused timer in the state that it had.</summary>
    /// <returns>True when the timer resumed. False when it is not paused.</returns>
    public bool Resume()
    {
        if (State != TimedSetState.Paused)
        {
            return false;
        }

        _last = _clock.GetTimestamp();
        State = _pausedFrom;
        return true;
    }

    /// <summary>
    /// Ends the set now. In the lead-in it cancels. A run of less than one whole second is no set, so it cancels too. Else the
    /// set ends with the real time.
    /// </summary>
    /// <returns>The result, or null when nothing is to save: the timer is back to idle.</returns>
    public TimedSetResult? Stop()
    {
        if (State is TimedSetState.Idle or TimedSetState.Done)
        {
            return Result;
        }

        Tick();
        if (State == TimedSetState.Done)
        {
            return Result;
        }

        int seconds = Math.Min(WholeSecondsElapsed, MAXIMUM_SECONDS);
        if (Phase == TimedSetState.LeadIn || seconds < 1)
        {
            Reset();
            return null;
        }

        Result = new TimedSetResult(seconds, ReachedTarget: false);
        State = TimedSetState.Done;
        return Result;
    }

    /// <summary>Goes back to idle and forgets the result.</summary>
    public void Reset()
    {
        State = TimedSetState.Idle;
        Result = null;
        Elapsed = TimeSpan.Zero;
        Target = TimeSpan.Zero;
        _leadInLeft = TimeSpan.Zero;
        _lastLeadInCue = 0;
        _lastCountdownCue = int.MaxValue;
    }

    private void Advance()
    {
        // The monotonic reading, so a change of the wall clock by the user or the network adds and removes no time.
        long now = _clock.GetTimestamp();
        TimeSpan delta = _clock.GetElapsedTime(_last, now);
        _last = now;
        if (delta <= TimeSpan.Zero)
        {
            return;
        }

        if (State == TimedSetState.LeadIn)
        {
            if (delta < _leadInLeft)
            {
                _leadInLeft -= delta;
                return;
            }

            delta -= _leadInLeft;
            _leadInLeft = TimeSpan.Zero;
            State = TimedSetState.Running;
        }

        if (State is TimedSetState.Running or TimedSetState.Overtime)
        {
            Elapsed += delta;
            if (State == TimedSetState.Running && Elapsed >= Target)
            {
                ReachTarget();
            }
        }
    }

    private void ReachTarget()
    {
        if (CountsOnPastTarget)
        {
            State = TimedSetState.Overtime;
            return;
        }

        Elapsed = Target;
        Result = new TimedSetResult((int)Target.TotalSeconds, ReachedTarget: true);
        State = TimedSetState.Done;
    }

    /// <summary>Gives each signal that is due and was not given: the lead-in seconds, the last three seconds and the target.</summary>
    private void Signal()
    {
        if (State == TimedSetState.LeadIn && LeadInSecondsLeft is > 0 and int leadIn && leadIn != _lastLeadInCue)
        {
            _lastLeadInCue = leadIn;
            _cues.LeadInTick(leadIn);
        }

        if (State == TimedSetState.Running && SecondsLeft is >= 1 and <= COUNTDOWN_SECONDS && SecondsLeft < _lastCountdownCue)
        {
            _lastCountdownCue = SecondsLeft;
            _cues.CountdownTick(SecondsLeft);
        }

        if (_lastCountdownCue != 0 && (State == TimedSetState.Overtime || (State == TimedSetState.Done && Result is { ReachedTarget: true })))
        {
            _lastCountdownCue = 0;
            _cues.Finished();
        }
    }
}
