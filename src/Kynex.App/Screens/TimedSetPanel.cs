using System;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The timer of the current timed set (R24) for the screen: the state of the ring, its texts and the message after a set that
/// was not saved. The state machine is <see cref="TimedSetTimer"/>. This class turns its state into what the screen shows,
/// and it announces only a change of state: the caption of the ring changes at the lead-in, the run, the overtime and the
/// pause, and never every second.
/// </summary>
internal sealed class TimedSetPanel : ObservableObject
{
    private readonly ValueFormatter _formatter;
    private readonly ScreenContext _context;
    private readonly Guid _sessionId;
    private readonly SetEntry _entry;
    private readonly ITimedSetHost _host;
    private bool _ended;
    private bool _restWasRunning;

    /// <summary>Initializes a new instance of the <see cref="TimedSetPanel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="sessionId">The open session.</param>
    /// <param name="entry">The inputs of the current set.</param>
    /// <param name="host">The workout screen that owns the panel.</param>
    public TimedSetPanel(ScreenContext context, Guid sessionId, SetEntry entry, ITimedSetHost host)
    {
        _context = context;
        _formatter = context.Formatter;
        _sessionId = sessionId;
        _entry = entry;
        _host = host;
        Timer = new TimedSetTimer(context.Services.Clock, context.Services.TimerCues);
        StartCommand = new AsyncCommand(StartAsync, () => IsIdle && host.CanStartTimed);
        StopCommand = new AsyncCommand(StopAsync, () => IsBusy);
        DismissNoticeCommand = new AsyncCommand(DismissNoticeAsync, () => HasNotice);
        Refresh();
    }

    /// <summary>Creates the panel of an active workout.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="sessionId">The open session.</param>
    /// <param name="entry">The inputs of the current set.</param>
    /// <param name="workout">The active workout that owns the panel.</param>
    /// <returns>The panel.</returns>
    internal static TimedSetPanel For(ScreenContext context, Guid sessionId, SetEntry entry, ActiveWorkoutViewModel workout)
    {
        return new TimedSetPanel(context, sessionId, entry, new WorkoutHost(workout));
    }

    /// <summary>Gets the command that starts the timer of the current timed set.</summary>
    public AsyncCommand StartCommand { get; }

    /// <summary>Gets the command that stops the run, or cancels the lead-in.</summary>
    public AsyncCommand StopCommand { get; }

    /// <summary>Gets the command that dismisses the message that a set was not saved.</summary>
    public AsyncCommand DismissNoticeCommand { get; }

    /// <summary>Gets a value indicating whether the current exercise is measured in time.</summary>
    public bool IsTimedSelected => _host.TimedActivityId is not null;

    /// <summary>Gets a value indicating whether Start is the primary action.</summary>
    public bool ShowsStart => IsTimedSelected && IsIdle;

    /// <summary>Gets a value indicating whether Stop is the primary action: the run or the overtime goes on.</summary>
    public bool ShowsStop => IsTimedSelected && IsRun;

    /// <summary>Gets a value indicating whether Cancel is the primary action: the lead-in counts down.</summary>
    public bool ShowsCancel => IsTimedSelected && IsLeadIn;

    /// <summary>Gets a value indicating whether the ring shows. It replaces the duration stepper while the timer runs.</summary>
    public bool ShowsRing => IsTimedSelected && IsBusy;

    /// <summary>Gets a value indicating whether Complete set is the primary action: any set but a timed set, and a timed set while the store saves it.</summary>
    public bool ShowsComplete => !IsTimedSelected || Timer.State == TimedSetState.Done;

    /// <summary>Gets a value indicating whether the secondary button for a timed set without the timer shows.</summary>
    public bool ShowsManual => IsTimedSelected && IsIdle;

    /// <summary>Gets the label of Start: the set and its target time, such as "Start set 2 · 1:00".</summary>
    public string StartLabel => _entry.TryReadTarget(out Duration? target)
        ? _formatter.Format(TextKey.TIMED_START, _formatter.Count(_host.NextSetNumber), _formatter.Duration(target.ToTimeSpan()))
        : _formatter.Format(TextKey.TIMED_START_NO_TIME, _formatter.Count(_host.NextSetNumber));

    /// <summary>Gets the label of Stop, which carries the name of the set.</summary>
    public string StopLabel => _formatter.Format(TextKey.TIMED_STOP, _formatter.Count(SetNumber));

    /// <summary>Gets the label of Cancel during the lead-in.</summary>
    public string CancelLabel => _formatter.Format(TextKey.TIMED_CANCEL, _formatter.Count(SetNumber));

    /// <summary>Gets the state machine.</summary>
    public TimedSetTimer Timer { get; }

    /// <summary>Gets the activity that the timer runs for, or null while the timer is idle.</summary>
    public Guid? ActivityId { get; private set; }

    /// <summary>Gets the number of the set that the timer runs for.</summary>
    public int SetNumber { get; private set; }

    /// <summary>Gets a value indicating whether the timer is idle, so the set waits for Start.</summary>
    public bool IsIdle => Timer.State == TimedSetState.Idle;

    /// <summary>Gets a value indicating whether a timer runs: the lead-in, the run, the overtime or a pause of them.</summary>
    public bool IsBusy => Timer.State is not (TimedSetState.Idle or TimedSetState.Done);

    /// <summary>Gets a value indicating whether the lead-in counts down, also while it is paused.</summary>
    public bool IsLeadIn => IsBusy && Timer.Phase == TimedSetState.LeadIn;

    /// <summary>Gets a value indicating whether the run or the overtime goes on, also while it is paused. Stop ends it.</summary>
    public bool IsRun => IsBusy && Timer.Phase is TimedSetState.Running or TimedSetState.Overtime;

    /// <summary>Gets a value indicating whether the set is past its target.</summary>
    public bool IsOvertime => IsBusy && Timer.Phase == TimedSetState.Overtime;

    /// <summary>Gets the share of the target that passed, from 0 to 1. The ring fills with it.</summary>
    public double Progress
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the large text in the center of the ring: the lead-in seconds, the remaining time or "+0:12".</summary>
    public string BigText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the caption under the large text. It changes only at a change of state, so a screen reader announces it.</summary>
    public string CaptionText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the total time in the overtime, such as "1:08 held", or an empty text.</summary>
    public string HeldText
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasHeldText));
            }
        }
    } = string.Empty;

    /// <summary>Gets a value indicating whether the total time shows.</summary>
    public bool HasHeldText => HeldText.Length > 0;

    /// <summary>Gets the accessible name of the ring: "N seconds left" or "N seconds over".</summary>
    public string RingName
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the message that a set was not saved, or null.</summary>
    public string? Notice
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasNotice));
            }
        }
    }

    /// <summary>Gets a value indicating whether the message that a set was not saved shows.</summary>
    public bool HasNotice => Notice is not null;

    /// <summary>Moves the timer to the time of the clock, and saves a set that reached its target in the first mode.</summary>
    /// <param name="restRunning">True when a rest counts down.</param>
    /// <param name="restOver">True when the rest time is over.</param>
    public void Tick(bool restRunning, bool restOver)
    {
        TickRest(restRunning, restOver);
        if (!IsBusy)
        {
            return;
        }

        (TimedSetState state, TimedSetState phase) = (Timer.State, Timer.Phase);
        Timer.Tick();
        Refresh();
        if (Timer.State == TimedSetState.Done && !_ended && Timer.Result is { } result)
        {
            _ended = true;
            Detached.Run(SaveAsync(result));
        }

        if (state != Timer.State || phase != Timer.Phase)
        {
            Changed();
        }
    }

    /// <summary>Follows the workout after a reload: a timer of another exercise ends, and the timer pauses and resumes with the workout.</summary>
    public void Sync()
    {
        if (IsBusy && ActivityId != _host.TimedActivityId)
        {
            Clear();
            Detached.Run(EndMarkerAsync());
        }

        if (_host.IsWorkoutPaused ? Timer.Pause() : Timer.Resume())
        {
            Refresh();
        }

        Changed();
    }

    /// <summary>Shows the message for a marker that a new process finds: the process ended while a timed set ran.</summary>
    /// <returns>A task that completes when the store answered.</returns>
    public async Task LoadNoticeAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            TimedSetMarker? marker = await _context.Services.TimedSets.FindMarkerAsync(_sessionId, ScreenContext.NoCancel).ConfigureAwait(true);
            if (marker is not null)
            {
                ShowNotice(marker.SetNumber);
            }
        }
        catch (WorkoutStoreException)
        {
            _host.Fail(_formatter.Format(TextKey.STATUS_READ_FAILED));
        }
    }

    /// <summary>Tells the screen that the typed target changed, so Start names the new time.</summary>
    public void RefreshStartLabel()
    {
        OnPropertyChanged(nameof(StartLabel));
    }

    /// <summary>Tells the screen that the timer or the selection changed, so the buttons and the locks follow.</summary>
    public void Changed()
    {
        foreach (string name in new[] { nameof(IsTimedSelected), nameof(ShowsStart), nameof(ShowsStop), nameof(ShowsCancel), nameof(ShowsRing), nameof(ShowsComplete), nameof(ShowsManual), nameof(StartLabel), nameof(StopLabel), nameof(CancelLabel) })
        {
            OnPropertyChanged(name);
        }

        _entry.IsTimerShown = ShowsRing;
        StartCommand.RaiseCanExecuteChanged();
        StopCommand.RaiseCanExecuteChanged();
        _host.TimerChanged();
    }

    private async Task StartAsync()
    {
        if (_host.TimedActivityId is not { } activityId || !IsIdle || !_host.CanStartTimed)
        {
            return;
        }

        if (!_entry.TryReadTarget(out Duration? target) || !_entry.TryRead(target, out _))
        {
            _host.Reject(_formatter.Format(TextKey.STATUS_INVALID_SET));
            return;
        }

        TimedSetMarker marker = new(_sessionId, activityId, _host.NextSetNumber);
        TimedSetStart start;
        try
        {
            start = await _context.Services.TimedSets.BeginAsync(marker, _host.SelectedExerciseId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            _host.Fail(_formatter.Format(TextKey.STATUS_SAVE_FAILED));
            return;
        }

        if (Timer.Start(target.ToTimeSpan(), start.LeadIn, start.CountsOnPastTarget))
        {
            // The new marker replaces the old one, so a message about a set that was not saved ends here.
            HideNotice();
            ActivityId = activityId;
            SetNumber = marker.SetNumber;
            _ended = false;
            _host.Fail(text: null);
            if (_host.IsWorkoutPaused)
            {
                _ = Timer.Pause();
            }

            Refresh();
            Changed();
        }
    }

    private async Task StopAsync()
    {
        TimedSetResult? result = Timer.Stop();
        if (result is { } measured)
        {
            _ended = true;
            Refresh();
            Changed();
            await SaveAsync(measured).ConfigureAwait(true);
            return;
        }

        Clear();
        await EndMarkerAsync().ConfigureAwait(true);
    }

    /// <summary>Saves a timed set as Complete set does, with the measured time and the typed weight.</summary>
    /// <param name="result">The measured time.</param>
    /// <returns>A task that completes when the store answered.</returns>
    private async Task SaveAsync(TimedSetResult result)
    {
        bool saved = false;
        if (ActivityId is { } activityId && Duration.TryFromSeconds(result.Seconds, out Duration? duration) && _entry.TryRead(duration, out SetMeasurement? measurement))
        {
            saved = await _host.RecordAsync(activityId, measurement).ConfigureAwait(true);
        }

        if (!saved)
        {
            // The measured time stays as a draft that Log set without the timer saves. The store keeps nothing of a failed save.
            _entry.DurationText = _formatter.Duration(TimeSpan.FromSeconds(result.Seconds));
        }

        Clear();
    }

    private async Task EndMarkerAsync()
    {
        try
        {
            await _context.Services.TimedSets.EndAsync(_sessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            // The marker stays. The next process says that a set was not saved, which is true of a cancelled set.
        }
    }

    private async Task DismissNoticeAsync()
    {
        try
        {
            await _context.Services.TimedSets.EndAsync(_sessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            _host.Fail(_formatter.Format(TextKey.STATUS_SAVE_FAILED));
            return;
        }

        HideNotice();
    }

    private void TickRest(bool running, bool over)
    {
        // The end of a rest is a signal of the same seam as the end of a timed set. A rest that was already over does not signal.
        if (running)
        {
            _restWasRunning = true;
            return;
        }

        if (over && _restWasRunning)
        {
            _context.Services.TimerCues.RestFinished();
        }

        _restWasRunning = false;
    }

    private void Clear()
    {
        Timer.Reset();
        ActivityId = null;
        _ended = false;
        Refresh();
        Changed();
    }

    /// <summary>Shows that the set of a number was not saved.</summary>
    /// <param name="setNumber">The number of the set.</param>
    public void ShowNotice(int setNumber)
    {
        Notice = _formatter.Format(TextKey.TIMED_NOT_SAVED, _formatter.Count(setNumber));
        DismissNoticeCommand.RaiseCanExecuteChanged();
    }

    private void HideNotice()
    {
        Notice = null;
        DismissNoticeCommand.RaiseCanExecuteChanged();
    }

    private void Refresh()
    {
        TimedSetState phase = Timer.Phase;
        (Progress, BigText, CaptionText, HeldText, RingName) = IsBusy ? Describe(phase) : (0.0, string.Empty, string.Empty, string.Empty, string.Empty);
        if (IsBusy && Timer.State == TimedSetState.Paused)
        {
            CaptionText = _formatter.Format(TextKey.TIMED_PAUSED);
        }

        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(IsLeadIn));
        OnPropertyChanged(nameof(IsRun));
        OnPropertyChanged(nameof(IsOvertime));
    }

    private (double Progress, string Big, string Caption, string Held, string Name) Describe(TimedSetState phase)
    {
        if (phase == TimedSetState.LeadIn)
        {
            int lead = Timer.LeadInSecondsLeft;
            return (0, _formatter.Count(lead), _formatter.Format(TextKey.TIMED_GET_READY), string.Empty, Seconds(TextKey.TIMED_RING_LEAD_IN, TextKey.TIMED_RING_LEAD_IN_ONE, lead));
        }

        if (phase == TimedSetState.Overtime)
        {
            int over = Timer.WholeSecondsOver;
            return (
                1,
                _formatter.Format(TextKey.TIMED_OVER, _formatter.Duration(TimeSpan.FromSeconds(over))),
                _formatter.Format(TextKey.TIMED_PAST_TARGET),
                _formatter.Format(TextKey.TIMED_HELD, _formatter.Duration(TimeSpan.FromSeconds(Timer.WholeSecondsElapsed))),
                Seconds(TextKey.TIMED_RING_OVER, TextKey.TIMED_RING_OVER_ONE, over));
        }

        int left = Timer.SecondsLeft;
        return (Timer.Progress, _formatter.Duration(TimeSpan.FromSeconds(left)), _formatter.Format(TextKey.TIMED_LEFT), string.Empty, Seconds(TextKey.TIMED_RING_LEFT, TextKey.TIMED_RING_LEFT_ONE, left));
    }

    private string Seconds(string key, string oneKey, int seconds)
    {
        return _formatter.Format(seconds == 1 ? oneKey : key, _formatter.Count(seconds));
    }


    private sealed class WorkoutHost(ActiveWorkoutViewModel workout) : ITimedSetHost
    {
        private readonly ActiveWorkoutViewModel _workout = workout;

        public Guid? TimedActivityId => _workout.CurrentActivity is { Form: MeasurementForm.Duration or MeasurementForm.WeightAndDuration } activity ? activity.Id : null;

        public Guid? SelectedExerciseId => _workout.CurrentActivity?.Exercise?.ExerciseId;

        public int NextSetNumber => _workout.NextSetNumber;

        public bool CanStartTimed => _workout.CanStartTimed;

        public bool IsWorkoutPaused => _workout.IsPaused;

        public Task<bool> RecordAsync(Guid activityId, SetMeasurement measurement)
        {
            return _workout.RecordTimedAsync(activityId, measurement);
        }

        public void Reject(string text)
        {
            _workout.RejectTimedInput(text);
        }

        public void Fail(string? text)
        {
            _workout.SetStatus(text);
        }

        public void TimerChanged()
        {
            _workout.OnTimerChanged();
        }
    }
}
