using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.Recording;
using Kynex.Core.Training;

namespace Kynex.App;

/// <summary>
/// The heartbeat of the timers of the process, for a host that keeps them going without a screen (R16, R24). One call to
/// <see cref="Tick"/> moves the timed set and the rest to the clock, gives the cues that fall due and saves a set at its
/// target. Each cue falls due once, so a tick from the screen and a tick from the host do no harm together. It is not thread
/// safe: the screens and the host call it on the UI thread.
/// </summary>
public sealed class TimerPulse
{
    private static readonly TimeSpan s_longestWait = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_saveWait = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan s_margin = TimeSpan.FromMilliseconds(5);

    private readonly TimedSetRunner _runner;
    private readonly WorkoutRecording _recording;
    private readonly TimeProvider _clock;
    private readonly TimerCueScheduler _restCues;
    private string _key = string.Empty;

    internal TimerPulse(TimedSetRunner runner, WorkoutRecording recording, TimeProvider clock, ITimerCues cues, TimerAlertPreference alerts)
    {
        _runner = runner;
        _recording = recording;
        _clock = clock;
        _restCues = new TimerCueScheduler(cues, alerts);
        _runner.Changed += (_, _) => CheckStatus();
    }

    /// <summary>Occurs when what counts changes: a timer starts, ends, pauses, or a rest changes its end. It does not occur for each second.</summary>
    public event EventHandler? StatusChanged;

    /// <summary>Gets the time until the next tick is needed, or null when no timer needs one. A host sleeps until then, or one second at most.</summary>
    public TimeSpan? NextTickDelay
    {
        get
        {
            TimeSpan? delay = _runner.IsSaving || _runner.IsStarting ? s_saveWait : null;
            delay = Sooner(delay, _runner.Timer.UntilNextCue);
            return Sooner(delay, RestWait());
        }
    }

    /// <summary>Gets the timer that counts now, as the host shows it.</summary>
    public TimerStatus Status
    {
        get
        {
            TimedSetTimer timer = _runner.Timer;
            WorkoutSession? session = _recording.OpenSession;
            return timer.State switch
            {
                TimedSetState.LeadIn => Timed(session, TimerKind.LeadIn, timer.LeadInRemaining),
                TimedSetState.Running => Timed(session, TimerKind.Run, timer.Remaining),
                TimedSetState.Overtime => Timed(session, TimerKind.Overtime, timer.Over),
                TimedSetState.Idle or TimedSetState.Paused or TimedSetState.Done => RestStatus(session),
                _ => TimerStatus.None,
            };
        }
    }

    /// <summary>Moves the timers to the clock. The shell calls it once a second on every screen, and a host calls it while a timer counts.</summary>
    public void Tick()
    {
        _runner.Tick();
        WorkoutSession? session = _recording.OpenSession;
        if (session?.Rest is { } rest)
        {
            DateTimeOffset now = _clock.GetUtcNow();
            _restCues.ObserveRest(session.GetRestRemaining(now), rest.StartedAt, session.GetRestOverrun(now) ?? TimeSpan.Zero);
        }
        else
        {
            _restCues.ObserveRest(remaining: null, DateTimeOffset.MinValue);
        }

        CheckStatus();
    }

    /// <summary>Stops the running timed set as the Stop button of the screen does, and cancels the lead-in. A paused or idle timer does nothing.</summary>
    /// <returns>A task that completes when the store answered.</returns>
    public Task StopTimedSetAsync()
    {
        return _runner.Timer.State is TimedSetState.LeadIn or TimedSetState.Running or TimedSetState.Overtime ? _runner.StopAsync() : Task.CompletedTask;
    }

    private static TimeSpan? Sooner(TimeSpan? first, TimeSpan? second)
    {
        if (second is not { } due)
        {
            return first;
        }

        TimeSpan wait = TimeSpan.FromTicks(Math.Min(Math.Max((due + s_margin).Ticks, TimeSpan.TicksPerMillisecond * 20), s_longestWait.Ticks));
        return first is { } current && current < wait ? current : wait;
    }

    private TimerStatus Timed(WorkoutSession? session, TimerKind kind, TimeSpan time)
    {
        string name = session?.Activities.FirstOrDefault(activity => activity.Id == _runner.ActivityId)?.ExerciseName ?? string.Empty;
        return new TimerStatus(kind, name, _runner.SetNumber, time);
    }

    private TimerStatus RestStatus(WorkoutSession? session)
    {
        return session is { State: WorkoutSessionState.Active } && session.GetRestRemaining(_clock.GetUtcNow()) is { } left && left > TimeSpan.Zero
            ? new TimerStatus(TimerKind.Rest, string.Empty, 0, left)
            : TimerStatus.None;
    }

    private TimeSpan? RestWait()
    {
        WorkoutSession? session = _recording.OpenSession;
        return session is { State: WorkoutSessionState.Active } && session.GetRestRemaining(_clock.GetUtcNow()) is { } left && left > TimeSpan.Zero
            ? TimerCueScheduler.UntilNextCue(left)
            : null;
    }

    private void CheckStatus()
    {
        TimerStatus status = Status;
        string key = status.Kind == TimerKind.Rest && _recording.OpenSession?.Rest is { } rest
            ? string.Create(CultureInfo.InvariantCulture, $"{status.Kind}|{rest.StartedAt.UtcTicks}|{rest.Duration.Ticks}")
            : string.Create(CultureInfo.InvariantCulture, $"{status.Kind}|{status.Name}|{status.SetNumber}");
        if (!string.Equals(key, _key, StringComparison.Ordinal))
        {
            _key = key;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
