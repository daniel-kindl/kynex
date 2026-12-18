using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The active workout. The current exercise, its inputs, its sets and Complete Set come
/// first. The rest, the elapsed time and the other activities come after them. After each command the screen reads
/// the session again from the store, so it shows only what the store keeps.
/// </summary>
internal sealed partial class ActiveWorkoutViewModel : Screen
{
    private static readonly TimeSpan s_restStep = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan s_restOverShown = TimeSpan.FromSeconds(10);

    private WorkoutSession? _session;
    private DisplayUnits _units = DisplayUnits.Default;
    private Guid? _selectedId;
    private bool _hasLoaded;

    /// <summary>Initializes a new instance of the <see cref="ActiveWorkoutViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="sessionId">The open session.</param>
    public ActiveWorkoutViewModel(ScreenContext context, Guid sessionId)
        : base(context)
    {
        SessionId = sessionId;
        CompleteSetCommand = new AsyncCommand(CompleteSetAsync, () => IsActive && Selected is { IsCardio: false });
        CancelEditCommand = new AsyncCommand(CancelEditAsync, () => IsCorrecting);
        Entry = new SetEntry(context.Formatter);
        Cardio = new CardioPanel(context.Formatter);
        HeartRate = HeartRatePanel.For(context);
        Live = new LiveHeartRate(context);
        Recording = new RecordingPanel(context);
        LastTime = new LastTimePanel(context);
        OpenSensorsCommand = new AsyncCommand(() =>
        {
            IsSheetOpen = false;
            return Context.Navigator.ShowSensorsAsync();
        });
        OpenSheetCommand = new AsyncCommand(() =>
        {
            IsSheetOpen = true;
            return Task.CompletedTask;
        });
        CloseSheetCommand = new AsyncCommand(() =>
        {
            IsSheetOpen = false;
            return Task.CompletedTask;
        });
        (StartCardioCommand, StopCardioCommand, SaveCardioCommand) = CreateCardioCommands();
        AddRestCommand = new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.AdjustRestAsync(SessionId, s_restStep, ScreenContext.NoCancel)), () => HasRest);
        SubtractRestCommand = new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.AdjustRestAsync(SessionId, -s_restStep, ScreenContext.NoCancel)), () => HasRest);
        SkipRestCommand = new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.SkipRestAsync(SessionId, ScreenContext.NoCancel)), () => HasRest);
        PauseCommand = new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.PauseAsync(SessionId, ScreenContext.NoCancel)), () => IsActive);
        ResumeCommand = new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.ResumeAsync(SessionId, ScreenContext.NoCancel)), () => IsPaused);
        FinishCommand = new AsyncCommand(AskFinishAsync);
        DiscardCommand = new AsyncCommand(AskDiscardAsync);
        Picker = ExercisePicker.ForCatalog(
            Context,
            AddExerciseAsync,
            AddCardioAsync,
            () => Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED),
            OnPickerOpenChanged);
        OpenPickerCommand = new AsyncCommand(() =>
        {
            IsSheetOpen = false;
            return Picker.OpenAsync();
        });
        BackCommand = CreateBackCommand();
    }

    /// <summary>Gets the session.</summary>
    public Guid SessionId { get; }

    /// <summary>Gets the line with the sets of the last completed workout that has the current exercise.</summary>
    public LastTimePanel LastTime { get; }

    /// <summary>Gets the activities in order.</summary>
    public ObservableCollection<ActivityItem> Activities { get; } = [];

    /// <summary>Gets the current activity, or null when the workout has none.</summary>
    public ActivityItem? Selected
    {
        get;
        private set
        {
            if (field?.ActivityId != value?.ActivityId)
            {
                ClearInputStatus();
            }

            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasSelected));
                OnPropertyChanged(nameof(IsStrengthSelected));
                OnPropertyChanged(nameof(IsCardioSelected));
                CompleteSetCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether an activity is current.</summary>
    public bool HasSelected => Selected is not null;

    /// <summary>Gets a value indicating whether the current activity is a strength exercise.</summary>
    public bool IsStrengthSelected => Selected is { IsCardio: false };

    /// <summary>Gets a value indicating whether the current activity is cardio.</summary>
    public bool IsCardioSelected => Selected is { IsCardio: true };

    /// <summary>Gets a value indicating whether the workout has no activity yet.</summary>
    public bool IsEmpty => Activities.Count == 0;

    /// <summary>Gets a value indicating whether the workout has two or more activities, so the order can change.</summary>
    public bool CanReorder => Activities.Count > 1;

    /// <summary>Gets a value indicating whether the workout is active.</summary>
    public bool IsActive => _session?.State == WorkoutSessionState.Active;

    /// <summary>Gets a value indicating whether the workout is paused.</summary>
    public bool IsPaused => _session?.State == WorkoutSessionState.Paused;

    /// <summary>Gets the state of the workout as text: active or paused.</summary>
    public string StateText => Context.Formatter.Format(IsPaused ? TextKey.STATE_PAUSED : TextKey.STATE_ACTIVE);

    /// <summary>Gets the active time of the workout.</summary>
    public string ElapsedText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the inputs of the next set or of the set that they correct.</summary>
    public SetEntry Entry { get; }

    /// <summary>Gets the set that the inputs correct, or null when the inputs record a new set.</summary>
    public SetItem? EditingSet
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsCorrecting));
                OnPropertyChanged(nameof(CompleteSetLabel));
                OnPropertyChanged(nameof(EntryTitle));
                CancelEditCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether the inputs correct a recorded set.</summary>
    public bool IsCorrecting => EditingSet is not null;

    /// <summary>
    /// Gets or sets a value indicating whether the next set is a warm-up set (R4). A warm-up set adds no volume and no
    /// record. The value turns off after each recorded set, so that a working set is never a warm-up by mistake.
    /// </summary>
    public bool IsWarmup
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Gets the label of the primary action: Complete set, or Save correction.</summary>
    public string CompleteSetLabel => Context.Formatter.Format(IsCorrecting ? TextKey.SAVE_CORRECTION : TextKey.COMPLETE_SET);

    /// <summary>Gets the title of the inputs: the next set number, or the set that the inputs correct.</summary>
    public string EntryTitle => EditingSet is { } set
        ? Context.Formatter.Format(TextKey.CORRECTING_SET, set.Number)
        : Context.Formatter.Format(TextKey.SET_NUMBER, Context.Formatter.Count((Selected?.Sets.Count ?? 0) + 1));

    /// <summary>Gets a value indicating whether a rest timer exists.</summary>
    public bool HasRest => _session?.Rest is not null;

    /// <summary>Gets a value indicating whether the rest strip shows: a rest runs, or it ended less than 10 s ago.</summary>
    public bool ShowsRest => IsRestRunning || ShowsRestOver;

    /// <summary>Gets a value indicating whether the rest counts down.</summary>
    public bool IsRestRunning => HasRest && !IsRestOver;

    /// <summary>Gets a value indicating whether the strip says that the rest is over. It does so for 10 s.</summary>
    public bool ShowsRestOver
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowsRest));
            }
        }
    }

    /// <summary>Gets a value indicating whether the workout sheet shows.</summary>
    public bool IsSheetOpen
    {
        get;
        private set
        {
            if (SetProperty(ref field, value) && !value)
            {
                CloseActions();
            }
        }
    }

    /// <summary>Gets the command that opens the workout sheet.</summary>
    public AsyncCommand OpenSheetCommand { get; }

    /// <summary>Gets the command that closes the workout sheet.</summary>
    public AsyncCommand CloseSheetCommand { get; }

    /// <summary>Gets the remaining rest time.</summary>
    public string RestText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the share of the rest that has passed, from 0 to 1.</summary>
    public double RestProgress
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets a value indicating whether the rest time is over.</summary>
    public bool IsRestOver
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowsRest));
                OnPropertyChanged(nameof(IsRestRunning));
            }
        }
    }

    /// <summary>Gets the question that waits for an answer, or null.</summary>
    public Confirmation? Confirmation
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasConfirmation));
                OnPropertyChanged(nameof(ShowsWorkout));
                if (value is not null)
                {
                    IsSheetOpen = false;
                }
            }
        }
    }

    /// <summary>Gets a value indicating whether a question shows.</summary>
    public bool HasConfirmation => Confirmation is not null;

    /// <summary>Gets the exercise picker.</summary>
    public ExercisePicker Picker { get; }

    /// <summary>Gets a value indicating whether the exercise picker shows.</summary>
    public bool IsPickerOpen => Picker.IsOpen;

    /// <summary>Gets a value indicating whether the workout shows: no question and no picker covers it.</summary>
    public bool ShowsWorkout => Confirmation is null && !IsPickerOpen;

    /// <summary>Gets a value indicating whether the current strength exercise has no set yet.</summary>
    public bool HasNoSets => Selected is { IsCardio: false, Sets.Count: 0 };

    /// <summary>Gets the command that records the typed set, or saves the correction.</summary>
    public AsyncCommand CompleteSetCommand { get; }

    /// <summary>Gets the command that stops a correction and changes nothing.</summary>
    public AsyncCommand CancelEditCommand { get; }

    /// <summary>Gets the command that adds 15 seconds to the rest.</summary>
    public AsyncCommand AddRestCommand { get; }

    /// <summary>Gets the command that takes 15 seconds from the rest.</summary>
    public AsyncCommand SubtractRestCommand { get; }

    /// <summary>Gets the command that ends the rest now.</summary>
    public AsyncCommand SkipRestCommand { get; }

    /// <summary>Gets the command that pauses the workout.</summary>
    public AsyncCommand PauseCommand { get; }

    /// <summary>Gets the command that resumes the workout.</summary>
    public AsyncCommand ResumeCommand { get; }

    /// <summary>Gets the command that asks to finish the workout.</summary>
    public AsyncCommand FinishCommand { get; }

    /// <summary>Gets the command that asks to discard the workout.</summary>
    public AsyncCommand DiscardCommand { get; }

    /// <summary>Gets the command that goes back to Train. The workout stays open.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the command that opens the exercise picker.</summary>
    public AsyncCommand OpenPickerCommand { get; }

    private MeasurementForm? CurrentForm => Selected is { } selected ? _session?.Activities.FirstOrDefault(activity => activity.Id == selected.ActivityId)?.Form : null;

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        try
        {
            _units = await Context.Services.Settings.GetDisplayUnitsAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }

        await ReloadAsync(prefill: true).ConfigureAwait(true);
        if (Recording.IsHeld)
        {
            // A question holds the recording back. Show the gaps only.
            await Recording.LoadAsync(SessionId).ConfigureAwait(true);
            return;
        }

        await SyncRecordingAsync().ConfigureAwait(true);
        await LoadLiveAsync().ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public override void Tick()
    {
        HeartRate.Refresh();
        Recording.RefreshNotificationState();
        Recording.ApplyOutsideChange(ApplyOutsideChangeAsync);

        if (_session is not { } session)
        {
            return;
        }

        DateTimeOffset now = Context.Services.Clock.GetUtcNow();
        ElapsedText = Context.Formatter.Duration(session.GetActiveDuration(now));
        TimeSpan? remaining = session.GetRestRemaining(now);
        RestText = remaining is { } value ? Context.Formatter.Duration(Ceiling(value)) : string.Empty;
        IsRestOver = remaining == TimeSpan.Zero;
        ShowsRestOver = IsRestOver && session.GetRestOverrun(now) < s_restOverShown;
        RestProgress = remaining is { } left && session.Rest is { Duration.Ticks: > 0 } rest ? Math.Clamp(1 - (left / rest.Duration), 0, 1) : 0;
        Live.Refresh(now, IsActive, session.Rest?.StartedAt);
        RefreshZoneStrip();
        TickCardio(session, now);
    }

    /// <inheritdoc/>
    public override bool HasOverlay => !ShowsWorkout || IsSheetOpen;

    /// <inheritdoc/>
    public override bool TryCloseOverlay()
    {
        if (IsSheetOpen)
        {
            IsSheetOpen = false;
            return true;
        }

        if (Confirmation is not null)
        {
            Confirmation = null;
            Recording.Release(SessionId);
            return true;
        }

        return Picker.Close();
    }

    /// <summary>Adds a strength exercise as the last activity and makes it the current one.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    public async Task AddExerciseAsync(Guid exerciseId)
    {
        Guid activityId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        if (await RunAsync(() => Context.Services.Sessions.AddActivityAsync(SessionId, activityId, exerciseId, ScreenContext.NoCancel), reload: false).ConfigureAwait(true))
        {
            _selectedId = activityId;
            _ = Picker.Close();
            await ReloadAsync(prefill: true).ConfigureAwait(true);
        }
    }

    private static TimeSpan Ceiling(TimeSpan value)
    {
        return TimeSpan.FromSeconds(Math.Ceiling(value.TotalSeconds));
    }

    private static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (T item in items)
        {
            collection.Add(item);
        }
    }

    private void OnPickerOpenChanged()
    {
        if (Picker.IsOpen)
        {
            IsSheetOpen = false;
        }

        OnPropertyChanged(nameof(IsPickerOpen));
        OnPropertyChanged(nameof(ShowsWorkout));
    }

    private async Task CompleteSetAsync()
    {
        if (Selected is not { IsCardio: false } selected)
        {
            return;
        }

        if (!Entry.TryRead(out SetMeasurement? measurement))
        {
            RejectInput(Context.Formatter.Format(TextKey.STATUS_INVALID_SET));
            return;
        }

        if (EditingSet is { } editing)
        {
            if (await RunAsync(() => Context.Services.Sessions.CorrectSetAsync(SessionId, editing.SetId, measurement, ScreenContext.NoCancel), reload: false).ConfigureAwait(true))
            {
                EditingSet = null;
                await ReloadAsync(prefill: true).ConfigureAwait(true);
            }

            return;
        }

        Guid setId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        bool isWarmup = IsWarmup;
        if (await RunAsync(() => Context.Services.Sessions.RecordSetAsync(SessionId, selected.ActivityId, setId, measurement, isWarmup, ScreenContext.NoCancel)).ConfigureAwait(true))
        {
            IsWarmup = false;
        }
    }

    private Task CancelEditAsync()
    {
        EditingSet = null;
        Status = null;
        Prefill();
        return Task.CompletedTask;
    }

    /// <summary>Opens the question to finish, as Finish does.</summary>
    /// <returns>A task that completes when the question shows.</returns>
    public Task AskFinishAsync()
    {
        Confirmation = Ask(
            TextKey.FINISH_TITLE,
            TextKey.FINISH_MESSAGE,
            TextKey.CONFIRM_FINISH,
            isDestructive: false,
            async () =>
            {
                if (await RunAsync(() => Recording.FinishAsync(SessionId), reload: false).ConfigureAwait(true))
                {
                    await Context.Navigator.ShowSummaryAsync(SessionId).ConfigureAwait(true);
                }
                else
                {
                    // The recording records the open session again. Show the session and its gaps as they are.
                    await ReloadAsync(prefill: false).ConfigureAwait(true);
                    await Recording.LoadAsync(SessionId).ConfigureAwait(true);
                    HeartRate.Refresh();
                }
            });
        return Task.CompletedTask;
    }

    /// <summary>Opens the question to discard, as Discard does.</summary>
    /// <returns>A task that completes when the question shows.</returns>
    public Task AskDiscardAsync()
    {
        Confirmation = Ask(
            TextKey.DISCARD_TITLE,
            TextKey.DISCARD_MESSAGE,
            TextKey.CONFIRM_DISCARD,
            isDestructive: true,
            async () =>
            {
                if (await RunAsync(() => Recording.DiscardAsync(SessionId), reload: false).ConfigureAwait(true))
                {
                    await Context.Navigator.ShowTrainAsync().ConfigureAwait(true);
                }
                else
                {
                    // The recording records the open session again. Show the session and its gaps as they are.
                    await ReloadAsync(prefill: false).ConfigureAwait(true);
                    await Recording.LoadAsync(SessionId).ConfigureAwait(true);
                    HeartRate.Refresh();
                }
            });
        return Task.CompletedTask;
    }

    private Confirmation Ask(string titleKey, string messageKey, string confirmKey, bool isDestructive, Func<Task> action, params object[] values)
    {
        return new Confirmation(
            Context.Formatter.Format(titleKey, values),
            Context.Formatter.Format(messageKey, values),
            Context.Formatter.Format(confirmKey),
            Context.Formatter.Format(TextKey.CANCEL),
            isDestructive,
            new AsyncCommand(async () =>
            {
                Confirmation = null;
                Recording.Drop();
                await action().ConfigureAwait(true);
            }),
            new AsyncCommand(() =>
            {
                Confirmation = null;
                return Recording.ReleaseAsync(SessionId);
            }));
    }

    /// <summary>Runs a session command and shows its outcome.</summary>
    /// <param name="command">The command.</param>
    /// <param name="reload">True to read the session again after the command.</param>
    /// <param name="prefill">True to fill the inputs from the stored values after a change that the store applied.</param>
    /// <returns>True when the store applied the change.</returns>
    private async Task<bool> RunAsync(Func<Task<SessionCommandResult>> command, bool reload = true, bool prefill = true)
    {
        SessionCommandOutcome outcome;
        try
        {
            outcome = (await command().ConfigureAwait(true)).Outcome;
        }
        catch (WorkoutStoreException)
        {
            outcome = SessionCommandOutcome.StoreFailed;
        }

        Status = outcome == SessionCommandOutcome.Applied ? null : StatusFor(outcome);
        if (reload)
        {
            await ReloadAsync(prefill: prefill && outcome == SessionCommandOutcome.Applied).ConfigureAwait(true);
        }

        return outcome == SessionCommandOutcome.Applied;
    }

    private string StatusFor(SessionCommandOutcome outcome)
    {
        string key = (outcome, IsPaused) switch
        {
            (SessionCommandOutcome.StoreFailed, _) => TextKey.STATUS_SAVE_FAILED,
            (SessionCommandOutcome.InvalidState, true) => TextKey.STATUS_PAUSED,
            _ => TextKey.STATUS_NOT_APPLIED,
        };
        return Context.Formatter.Format(key);
    }

    private async Task ReloadAsync(bool prefill)
    {
        Recording.SeeRevision();
        try
        {
            _session = await Context.Services.Sessions.FindAsync(SessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        if (_session is null)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        Replace(Activities, _session.Activities.Select((activity, index) => ToItem(activity, index, _session.Activities.Count)));
        Guid? wanted = _selectedId ?? (_hasLoaded ? null : _session.MostRecentActivityId);
        _hasLoaded = true;
        ActivityItem? selected = Activities.FirstOrDefault(item => item.ActivityId == wanted) ?? Activities.FirstOrDefault();
        foreach (ActivityItem item in Activities)
        {
            item.IsSelected = ReferenceEquals(item, selected);
        }

        _selectedId = selected?.ActivityId;
        Selected = selected;
        await LastTime.ShowAsync(_session.Activities.FirstOrDefault(activity => activity.Id == selected?.ActivityId), _units.Weight).ConfigureAwait(true);
        ReloadCardio(prefill);
        OnStateChanged();
        if (prefill)
        {
            Prefill();
        }

        Tick();
    }

    /// <summary>Starts the heart rate trend from the ledger and takes the zones of the workout.</summary>
    private async Task LoadLiveAsync()
    {
        if (await Live.LoadAsync(SessionId).ConfigureAwait(true))
        {
            Tick();
        }
    }

    private void OnStateChanged()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CanReorder));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(IsPaused));
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(HasRest));
        OnPropertyChanged(nameof(IsRestRunning));
        OnPropertyChanged(nameof(ShowsRest));
        OnPropertyChanged(nameof(EntryTitle));
        OnPropertyChanged(nameof(HasNoSets));
        Entry.Configure(Selected is { IsCardio: false } ? CurrentForm : null, _units.Weight);
        foreach (AsyncCommand command in new[] { CompleteSetCommand, AddRestCommand, SubtractRestCommand, SkipRestCommand, PauseCommand, ResumeCommand })
        {
            command.RaiseCanExecuteChanged();
        }
    }

    /// <summary>Fills the inputs from the last set of the current activity, or from its next target.</summary>
    private void Prefill()
    {
        SessionActivity? activity = Selected is { } selected ? _session?.Activities.FirstOrDefault(candidate => candidate.Id == selected.ActivityId) : null;
        if (activity is not { IsCardio: false })
        {
            return;
        }

        Entry.Fill(NextValues(activity));
    }

    /// <summary>Gets the values for the next set: the next target, else the last set, else the last target.</summary>
    /// <param name="activity">The strength activity.</param>
    /// <returns>The values, or null when the activity has no set and no target.</returns>
    private static SetMeasurement? NextValues(SessionActivity activity)
    {
        return activity switch
        {
            _ when activity.Sets.Count < activity.Targets.Count => activity.Targets[activity.Sets.Count],
            { Sets.Count: > 0 } => activity.Sets[^1].Measurement,
            { Targets.Count: > 0 } => activity.Targets[^1],
            _ => null,
        };
    }

    private ActivityItem ToItem(SessionActivity activity, int index, int count)
    {
        Guid activityId = activity.Id;
        string name = Context.Formatter.ExerciseName(activity) ?? CardioName(activity.Cardio!.Type);
        List<SetItem> sets = [.. activity.Sets.Select((set, number) => ToSetItem(set, number + 1))];
        return new ActivityItem(
            activityId,
            name,
            activity.IsCardio ? CardioDetail(activity) : Context.Formatter.Count(sets.Count),
            activity.IsCardio ? null : Context.Formatter.Format(TextKey.DETAIL_SETS) + " " + Context.Formatter.Count(sets.Count),
            activity.IsCardio,
            sets,
            (
                Context.Formatter.Format(TextKey.SELECT_ACTIVITY_NAME, name),
                Context.Formatter.Format(TextKey.MOVE_UP_NAME, name),
                Context.Formatter.Format(TextKey.MOVE_DOWN_NAME, name),
                Context.Formatter.Format(TextKey.REMOVE_ACTIVITY_NAME, name)),
            (
                new AsyncCommand(() => SelectAsync(activityId)),
                new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.MoveActivityAsync(SessionId, activityId, index - 1, ScreenContext.NoCancel)), () => index > 0),
                new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.MoveActivityAsync(SessionId, activityId, index + 1, ScreenContext.NoCancel)), () => index < count - 1),
                new AsyncCommand(() => AskRemoveActivityAsync(activityId, name))))
        {
            ActionsName = Context.Formatter.Format(TextKey.ACTIONS_NAME, name),
            ToggleActionsCommand = new AsyncCommand(() =>
            {
                ToggleActions(activityId);
                return Task.CompletedTask;
            }),
        };
    }

    /// <summary>Opens the menu of an activity and closes the menu of each other one. A second tap closes it.</summary>
    /// <param name="activityId">The activity.</param>
    private void ToggleActions(Guid activityId)
    {
        foreach (ActivityItem item in Activities)
        {
            item.IsActionsOpen = item.ActivityId == activityId && !item.IsActionsOpen;
        }
    }

    private void CloseActions()
    {
        foreach (ActivityItem item in Activities)
        {
            item.IsActionsOpen = false;
        }
    }

    private SetItem ToSetItem(WorkingSet set, int number)
    {
        string numberText = Context.Formatter.Format(set.IsWarmup ? TextKey.SET_NUMBER_WARM_UP : TextKey.SET_NUMBER, Context.Formatter.Count(number));
        SetItem? item = null;
        item = new SetItem(
            set.Id,
            numberText,
            Context.Formatter.SetValues(set.Measurement, _units.Weight),
            Context.Formatter.Format(TextKey.CORRECT_SET_NAME, numberText),
            Context.Formatter.Format(TextKey.REMOVE_SET_NAME, numberText),
            new AsyncCommand(() =>
            {
                EditingSet = item;
                Status = null;
                Entry.Fill(set.Measurement);
                return Task.CompletedTask;
            }),
            new AsyncCommand(() =>
            {
                Confirmation = Ask(
                    TextKey.REMOVE_SET_TITLE,
                    TextKey.REMOVE_SET_MESSAGE,
                    TextKey.CONFIRM_REMOVE_SET,
                    isDestructive: true,
                    async () =>
                    {
                        if (EditingSet?.SetId == set.Id)
                        {
                            EditingSet = null;
                        }

                        _ = await RunAsync(() => Context.Services.Sessions.RemoveSetAsync(SessionId, set.Id, ScreenContext.NoCancel)).ConfigureAwait(true);
                    },
                    numberText);
                return Task.CompletedTask;
            }));
        return item;
    }

    private Task AskRemoveActivityAsync(Guid activityId, string name)
    {
        Confirmation = Ask(
            TextKey.REMOVE_ACTIVITY_TITLE,
            TextKey.REMOVE_ACTIVITY_MESSAGE,
            TextKey.CONFIRM_REMOVE_ACTIVITY,
            isDestructive: true,
            async () =>
            {
                if (_selectedId == activityId)
                {
                    _selectedId = null;
                    EditingSet = null;
                }

                _ = await RunAsync(() => Context.Services.Sessions.RemoveActivityAsync(SessionId, activityId, ScreenContext.NoCancel)).ConfigureAwait(true);
            },
            name);
        return Task.CompletedTask;
    }

    private async Task SelectAsync(Guid activityId)
    {
        IsSheetOpen = false;
        _selectedId = activityId;
        EditingSet = null;
        await ReloadAsync(prefill: true).ConfigureAwait(true);
    }
}
