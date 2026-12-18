using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.Core.Training;

namespace Kynex.App;

/// <summary>
/// The timer of the running timed set (R24), one for the process. It owns the state machine, the values that the set keeps from
/// Start and the save at the end, and no screen. A screen presents it and may come and go: the shell ticks the runner on every
/// screen, so a set saves at its target also while the user looks at another screen. Each way to the end of the set, the tick, a
/// pause and Stop, leaves through one place, so the set is saved exactly once. A later slice puts a foreground service on it.
/// </summary>
/// <param name="sessions">The workout session commands.</param>
/// <param name="timedSets">The timed set commands.</param>
/// <param name="clock">The process clock. The timer reads its monotonic timestamp.</param>
/// <param name="cues">The signals of the timer.</param>
/// <param name="alerts">The setting Timer alerts.</param>
internal sealed class TimedSetRunner(WorkoutSessionCommands sessions, TimedSetCommands timedSets, TimeProvider clock, ITimerCues cues, TimerAlertPreference alerts)
{
    private Task _saving = Task.CompletedTask;
    private bool _saveStarted;

    /// <summary>Occurs when the timer starts, changes its state or ends, and when the set is cleared. It does not occur for each second.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the state machine.</summary>
    public TimedSetTimer Timer { get; } = new(clock, cues, alerts);

    /// <summary>Gets the identity of the running set, or empty while no set runs. A Stop action of a notification carries it, so a late action cannot stop a later set.</summary>
    public Guid RunId { get; private set; }

    /// <summary>Gets the workout of the running set, or null.</summary>
    public Guid? SessionId { get; private set; }

    /// <summary>Gets the activity of the running set, or null.</summary>
    public Guid? ActivityId { get; private set; }

    /// <summary>Gets the number of the running set.</summary>
    public int SetNumber { get; private set; }

    /// <summary>Gets a value indicating whether Start waits for the store.</summary>
    public bool IsStarting { get; private set; }

    /// <summary>Gets a value indicating whether the store saves the set that ended.</summary>
    public bool IsSaving { get; private set; }

    /// <summary>Gets the outcome of a set that ended while no screen showed it, or null. The next workout screen takes it.</summary>
    public TimedSetOutcome? LastOutcome { get; private set; }

    /// <summary>Gets the values that the running set took at Start, or null while no set runs.</summary>
    public SetMeasurement? Template { get; private set; }

    /// <summary>Gets a value indicating whether the running set is a warm-up set.</summary>
    public bool IsWarmup { get; private set; }

    /// <summary>Gets a value indicating whether a screen must not add an exercise or end the workout: the timer starts, runs or saves.</summary>
    public bool IsLocked => IsStarting || IsSaving || IsBusy;

    /// <summary>Gets a value indicating whether a timer runs: the lead-in, the run, the overtime or a pause of them.</summary>
    public bool IsBusy => Timer.State is not (TimedSetState.Idle or TimedSetState.Done);

    /// <summary>Gets or sets the screen that shows the set. The newest screen replaces the older one.</summary>
    public ITimedSetPresenter? Presenter { get; set; }

    /// <summary>Starts a timed set. The marker is durable before the lead-in begins.</summary>
    /// <param name="marker">The marker of the set.</param>
    /// <param name="exerciseId">The exercise, or null when it has no id.</param>
    /// <param name="target">The target time.</param>
    /// <param name="template">The values of the set at Start, with the weight that the set keeps. Later input changes do not reach it.</param>
    /// <param name="isWarmup">True for a warm-up set.</param>
    /// <param name="isStillValid">Checks after the store answered that the screen still has this workout, activity and set.</param>
    /// <returns>True when the timer started.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write the marker.</exception>
    public async Task<bool> StartAsync(TimedSetMarker marker, Guid? exerciseId, Duration target, SetMeasurement template, bool isWarmup, Func<bool> isStillValid)
    {
        ArgumentNullException.ThrowIfNull(marker);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(isStillValid);
        if (IsStarting || IsSaving || Timer.State != TimedSetState.Idle)
        {
            return false;
        }

        IsStarting = true;
        TimedSetStart start;
        try
        {
            start = await timedSets.BeginAsync(marker, exerciseId, CancellationToken.None).ConfigureAwait(true);
        }
        finally
        {
            IsStarting = false;
        }

        if (!isStillValid() || !Timer.Start(target.ToTimeSpan(), start.LeadIn, start.CountsOnPastTarget))
        {
            await EndMarkerAsync(marker.SessionId).ConfigureAwait(true);
            return false;
        }

        (SessionId, ActivityId, SetNumber, RunId) = (marker.SessionId, marker.ActivityId, marker.SetNumber, Guid.NewGuid());
        (Template, IsWarmup, _saveStarted, LastOutcome) = (template, isWarmup, false, null);
        NotifyChanged();
        return true;
    }

    /// <summary>Moves the timer to the clock. The shell calls it once a second on every screen.</summary>
    public void Tick()
    {
        if (!IsBusy)
        {
            return;
        }

        Change(Timer.Tick);
    }

    /// <summary>Freezes the timer with the workout.</summary>
    public void Pause()
    {
        Change(() => _ = Timer.Pause());
    }

    /// <summary>Continues the timer with the workout.</summary>
    public void Resume()
    {
        Change(() => _ = Timer.Resume());
    }

    /// <summary>Ends the set now: it saves the real time, or cancels the lead-in and a run of less than one second.</summary>
    /// <returns>A task that completes when the store answered.</returns>
    public async Task StopAsync()
    {
        TimedSetResult? result = null;
        Change(() => result = Timer.Stop());
        if (result is null)
        {
            await AbortAsync().ConfigureAwait(true);
            return;
        }

        await _saving.ConfigureAwait(true);
    }

    /// <summary>Takes the time of the clock, and waits for the save of a set that ended. A caller that changes the workout calls it first.</summary>
    /// <returns>A task that completes when the store answered.</returns>
    public Task SettleAsync()
    {
        Tick();
        return _saving;
    }

    /// <summary>Drops the timer and removes its marker. The set is not saved.</summary>
    /// <returns>A task that completes when the store answered.</returns>
    public async Task AbortAsync()
    {
        Guid? sessionId = SessionId;
        Clear();
        if (sessionId is { } id)
        {
            await EndMarkerAsync(id).ConfigureAwait(true);
        }
    }

    /// <summary>Drops the timer without the store, after the workout ended and took the marker with it.</summary>
    public void Abandon()
    {
        Clear();
    }

    /// <summary>Gives the outcome of a set that ended off screen to the screen that shows its workout, once.</summary>
    /// <param name="sessionId">The workout of the screen.</param>
    /// <returns>The outcome, or null.</returns>
    public TimedSetOutcome? TakeOutcome(Guid sessionId)
    {
        if (LastOutcome is not { } outcome || outcome.SessionId != sessionId)
        {
            return null;
        }

        LastOutcome = null;
        return outcome;
    }

    private void Change(Action change)
    {
        (TimedSetState state, TimedSetState phase) = (Timer.State, Timer.Phase);
        change();
        Observe();
        if (state != Timer.State || phase != Timer.Phase)
        {
            NotifyChanged();
        }
    }

    /// <summary>The one place where a set that ended is saved, whatever ended it. It starts the save once.</summary>
    private void Observe()
    {
        if (Timer.State != TimedSetState.Done || _saveStarted || Timer.Result is not { } result)
        {
            return;
        }

        _saveStarted = true;
        _saving = SaveAsync(result);
        Detached.Run(_saving);
    }

    private async Task SaveAsync(TimedSetResult result)
    {
        IsSaving = true;
        (Guid? sessionId, Guid? activityId, int setNumber, bool isWarmup) = (SessionId, ActivityId, SetNumber, IsWarmup);
        Presenter?.SaveStarted(setNumber);
        SessionCommandOutcome outcome = SessionCommandOutcome.StoreFailed;
        SetMeasurement? measurement = null;
        if (sessionId is { } session && activityId is { } activity && Template is { } template
            && Duration.TryFromSeconds(result.Seconds, out Duration? duration)
            && SetMeasurement.TryCreate(template.Form, template.Weight, template.Repetitions, duration, out measurement))
        {
            try
            {
                Guid setId = Guid.CreateVersion7(clock.GetUtcNow());
                outcome = (await sessions.RecordSetAsync(session, activity, setId, measurement, isWarmup, CancellationToken.None).ConfigureAwait(true)).Outcome;
            }
            catch (WorkoutStoreException)
            {
                outcome = SessionCommandOutcome.StoreFailed;
            }
        }

        Clear();
        if (Presenter is { } presenter)
        {
            await presenter.SaveFinishedAsync(outcome, result.Seconds).ConfigureAwait(true);
        }
        else if (sessionId is { } endedSession && activityId is { } endedActivity)
        {
            // No screen shows the set, so its outcome waits here for the next workout screen.
            LastOutcome = new TimedSetOutcome(endedSession, endedActivity, outcome, result.Seconds, measurement, isWarmup);
        }
    }

    private void Clear()
    {
        Timer.Reset();
        (SessionId, ActivityId, SetNumber, RunId, Template, IsWarmup, IsSaving, _saveStarted) = (null, null, 0, Guid.Empty, null, false, false, false);
        _saving = Task.CompletedTask;
        NotifyChanged();
    }

    private void NotifyChanged()
    {
        Presenter?.TimerChanged();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private async Task EndMarkerAsync(Guid sessionId)
    {
        try
        {
            await timedSets.EndAsync(sessionId, CancellationToken.None).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            // The marker stays. The next process says that a set was not saved, which is true of a cancelled set.
        }
    }
}
