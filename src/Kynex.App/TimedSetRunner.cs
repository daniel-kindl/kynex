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
internal sealed class TimedSetRunner(WorkoutSessionCommands sessions, TimedSetCommands timedSets, TimeProvider clock, ITimerCues cues)
{
    private SetMeasurement? _template;
    private bool _isWarmup;
    private Task _saving = Task.CompletedTask;
    private bool _saveStarted;

    /// <summary>Gets the state machine.</summary>
    public TimedSetTimer Timer { get; } = new(clock, cues);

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

    /// <summary>Gets the measured time of a set that the store did not save while no screen showed, or null.</summary>
    public int? UnsavedSeconds { get; private set; }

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

        (SessionId, ActivityId, SetNumber) = (marker.SessionId, marker.ActivityId, marker.SetNumber);
        (_template, _isWarmup, _saveStarted, UnsavedSeconds) = (template, isWarmup, false, null);
        Presenter?.TimerChanged();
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

    /// <summary>Gives the unsaved time to the screen that shows it, once.</summary>
    /// <returns>The measured time, or null.</returns>
    public int? TakeUnsaved()
    {
        int? seconds = UnsavedSeconds;
        UnsavedSeconds = null;
        return seconds;
    }

    private void Change(Action change)
    {
        (TimedSetState state, TimedSetState phase) = (Timer.State, Timer.Phase);
        change();
        Observe();
        if (state != Timer.State || phase != Timer.Phase)
        {
            Presenter?.TimerChanged();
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
        (Guid? sessionId, Guid? activityId, int setNumber) = (SessionId, ActivityId, SetNumber);
        Presenter?.SaveStarted(setNumber);
        SessionCommandOutcome outcome = SessionCommandOutcome.StoreFailed;
        if (sessionId is { } session && activityId is { } activity && _template is { } template
            && Duration.TryFromSeconds(result.Seconds, out Duration? duration)
            && SetMeasurement.TryCreate(template.Form, template.Weight, template.Repetitions, duration, out SetMeasurement? measurement))
        {
            try
            {
                Guid setId = Guid.CreateVersion7(clock.GetUtcNow());
                outcome = (await sessions.RecordSetAsync(session, activity, setId, measurement, _isWarmup, CancellationToken.None).ConfigureAwait(true)).Outcome;
            }
            catch (WorkoutStoreException)
            {
                outcome = SessionCommandOutcome.StoreFailed;
            }
        }

        UnsavedSeconds = outcome == SessionCommandOutcome.Applied ? null : result.Seconds;
        Clear();
        if (Presenter is { } presenter)
        {
            UnsavedSeconds = null;
            await presenter.SaveFinishedAsync(outcome, result.Seconds).ConfigureAwait(true);
        }
    }

    private void Clear()
    {
        Timer.Reset();
        (SessionId, ActivityId, SetNumber, _template, IsSaving, _saveStarted) = (null, null, 0, null, false, false);
        _saving = Task.CompletedTask;
        Presenter?.TimerChanged();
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
