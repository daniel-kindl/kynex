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
/// The active workout (R-007, R-056, R-057, R-063). The current exercise, its inputs, its sets and Complete Set come
/// first. The rest, the elapsed time and the other activities come after them. After each command the screen reads
/// the session again from the store, so it shows only what the store keeps.
/// </summary>
internal sealed partial class ActiveWorkoutViewModel : Screen
{
    private static readonly TimeSpan s_restStep = TimeSpan.FromSeconds(15);

    private WorkoutSession? _session;
    private DisplayUnits _units = DisplayUnits.Default;
    private Guid? _selectedId;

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
        (StartCardioCommand, StopCardioCommand, SaveCardioCommand) = CreateCardioCommands();
        AddRestCommand = new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.AdjustRestAsync(SessionId, s_restStep, ScreenContext.NoCancel)), () => HasRest);
        SubtractRestCommand = new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.AdjustRestAsync(SessionId, -s_restStep, ScreenContext.NoCancel)), () => HasRest);
        SkipRestCommand = new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.SkipRestAsync(SessionId, ScreenContext.NoCancel)), () => HasRest);
        PauseCommand = new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.PauseAsync(SessionId, ScreenContext.NoCancel)), () => IsActive);
        ResumeCommand = new AsyncCommand(() => RunAsync(() => Context.Services.Sessions.ResumeAsync(SessionId, ScreenContext.NoCancel)), () => IsPaused);
        FinishCommand = new AsyncCommand(AskFinishAsync);
        DiscardCommand = new AsyncCommand(AskDiscardAsync);
        OpenPickerCommand = new AsyncCommand(OpenPickerAsync);
        BackCommand = new AsyncCommand(async () => _ = await Context.Navigator.GoBackAsync().ConfigureAwait(true));
        ClosePickerCommand = new AsyncCommand(() =>
        {
            IsPickerOpen = false;
            return Task.CompletedTask;
        });
    }

    /// <summary>Gets the session.</summary>
    public Guid SessionId { get; }

    /// <summary>Gets the activities in order.</summary>
    public ObservableCollection<ActivityItem> Activities { get; } = [];

    /// <summary>Gets the current activity, or null when the workout has none.</summary>
    public ActivityItem? Selected
    {
        get;
        private set
        {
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

    /// <summary>Gets the label of the primary action: Complete set, or Save correction.</summary>
    public string CompleteSetLabel => Context.Formatter.Format(IsCorrecting ? TextKey.SAVE_CORRECTION : TextKey.COMPLETE_SET);

    /// <summary>Gets the title of the inputs: the next set number, or the set that the inputs correct.</summary>
    public string EntryTitle => EditingSet is { } set
        ? Context.Formatter.Format(TextKey.CORRECTING_SET, set.Number)
        : Context.Formatter.Format(TextKey.SET_NUMBER, Context.Formatter.Count((Selected?.Sets.Count ?? 0) + 1));

    /// <summary>Gets a value indicating whether a rest timer exists.</summary>
    public bool HasRest => _session?.Rest is not null;

    /// <summary>Gets the remaining rest time.</summary>
    public string RestText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether the rest time is over.</summary>
    public bool IsRestOver
    {
        get;
        private set => SetProperty(ref field, value);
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
            }
        }
    }

    /// <summary>Gets a value indicating whether a question shows.</summary>
    public bool HasConfirmation => Confirmation is not null;

    /// <summary>Gets a value indicating whether the exercise picker shows.</summary>
    public bool IsPickerOpen
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowsWorkout));
            }
        }
    }

    /// <summary>Gets a value indicating whether the workout shows: no question and no picker covers it.</summary>
    public bool ShowsWorkout => Confirmation is null && !IsPickerOpen;

    /// <summary>Gets or sets the search text of the exercise picker. A change searches again.</summary>
    public string SearchText
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasRecentChoices));
                OnPropertyChanged(nameof(HasCardioChoices));
                Detached.Run(SearchAsync(value));
            }
        }
    } = string.Empty;

    /// <summary>Gets the exercises that the search found, in name order.</summary>
    public ObservableCollection<ExerciseChoice> PickerResults { get; } = [];

    /// <summary>Gets the exercises that the user recorded last.</summary>
    public ObservableCollection<ExerciseChoice> RecentChoices { get; } = [];

    /// <summary>Gets the cardio kinds that the user can add.</summary>
    public ObservableCollection<ExerciseChoice> CardioChoices { get; } = [];

    /// <summary>Gets a value indicating whether the picker shows recent exercises: it has some, and no search runs.</summary>
    public bool HasRecentChoices => RecentChoices.Count > 0 && string.IsNullOrWhiteSpace(SearchText);

    /// <summary>Gets a value indicating whether the picker shows the cardio kinds: no search runs.</summary>
    public bool HasCardioChoices => CardioChoices.Count > 0 && string.IsNullOrWhiteSpace(SearchText);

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

    /// <summary>Gets the command that goes back to Home. The workout stays open (AC-058).</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the command that opens the exercise picker.</summary>
    public AsyncCommand OpenPickerCommand { get; }

    /// <summary>Gets the command that closes the exercise picker.</summary>
    public AsyncCommand ClosePickerCommand { get; }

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
    }

    /// <inheritdoc/>
    public override void Tick()
    {
        if (_session is not { } session)
        {
            return;
        }

        DateTimeOffset now = Context.Services.Clock.GetUtcNow();
        ElapsedText = Context.Formatter.Duration(session.GetActiveDuration(now));
        TimeSpan? remaining = session.GetRestRemaining(now);
        RestText = remaining is { } value ? Context.Formatter.Duration(Ceiling(value)) : string.Empty;
        IsRestOver = remaining == TimeSpan.Zero;
        TickCardio(session, now);
    }

    /// <inheritdoc/>
    public override bool HasOverlay => !ShowsWorkout;

    /// <inheritdoc/>
    public override bool TryCloseOverlay()
    {
        if (Confirmation is not null)
        {
            Confirmation = null;
            return true;
        }

        if (IsPickerOpen)
        {
            IsPickerOpen = false;
            return true;
        }

        return false;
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
            IsPickerOpen = false;
            await ReloadAsync(prefill: true).ConfigureAwait(true);
        }
    }

    /// <summary>Searches the exercises for the picker.</summary>
    /// <param name="text">The text to find.</param>
    /// <returns>A task that completes when the results show.</returns>
    public async Task SearchAsync(string text)
    {
        try
        {
            IReadOnlyList<ExerciseDefinition> found = await Context.Services.Catalog.SearchAsync(text ?? string.Empty, ScreenContext.NoCancel).ConfigureAwait(true);
            Replace(PickerResults, found.Select(ToChoice));
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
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

    private ExerciseChoice ToChoice(ExerciseDefinition exercise)
    {
        Guid exerciseId = exercise.Id;
        return new ExerciseChoice(
            exercise.Name,
            Context.Formatter.Format(FormKey(exercise.Form)),
            Context.Formatter.Format(TextKey.ADD_ACTIVITY_NAME, exercise.Name),
            new AsyncCommand(() => AddExerciseAsync(exerciseId)));
    }

    private async Task OpenPickerAsync()
    {
        SearchText = string.Empty;
        IsPickerOpen = true;
        try
        {
            IReadOnlyList<ExerciseDefinition> recent = await Context.Services.Catalog.RecentAsync(5, ScreenContext.NoCancel).ConfigureAwait(true);
            Replace(RecentChoices, recent.Select(ToChoice));
            OnPropertyChanged(nameof(HasRecentChoices));
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }

        Replace(CardioChoices, CardioOptions());
        OnPropertyChanged(nameof(HasCardioChoices));
        await SearchAsync(string.Empty).ConfigureAwait(true);
    }

    private async Task CompleteSetAsync()
    {
        if (Selected is not { IsCardio: false } selected)
        {
            return;
        }

        if (!Entry.TryRead(out SetMeasurement? measurement))
        {
            Status = Context.Formatter.Format(TextKey.STATUS_INVALID_SET);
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
        _ = await RunAsync(() => Context.Services.Sessions.RecordSetAsync(SessionId, selected.ActivityId, setId, measurement, ScreenContext.NoCancel)).ConfigureAwait(true);
    }

    private Task CancelEditAsync()
    {
        EditingSet = null;
        Status = null;
        Prefill();
        return Task.CompletedTask;
    }

    private Task AskFinishAsync()
    {
        Confirmation = Ask(
            TextKey.FINISH_TITLE,
            TextKey.FINISH_MESSAGE,
            TextKey.CONFIRM_FINISH,
            isDestructive: false,
            async () =>
            {
                if (await RunAsync(() => Context.Services.Sessions.CompleteAsync(SessionId, ScreenContext.NoCancel), reload: false).ConfigureAwait(true))
                {
                    await Context.Navigator.ShowSummaryAsync(SessionId).ConfigureAwait(true);
                }
            });
        return Task.CompletedTask;
    }

    private Task AskDiscardAsync()
    {
        Confirmation = Ask(
            TextKey.DISCARD_TITLE,
            TextKey.DISCARD_MESSAGE,
            TextKey.CONFIRM_DISCARD,
            isDestructive: true,
            async () =>
            {
                if (await RunAsync(() => Context.Services.Sessions.DiscardAsync(SessionId, ScreenContext.NoCancel), reload: false).ConfigureAwait(true))
                {
                    await Context.Navigator.ShowHomeAsync().ConfigureAwait(true);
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
                await action().ConfigureAwait(true);
            }),
            new AsyncCommand(() =>
            {
                Confirmation = null;
                return Task.CompletedTask;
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
        ActivityItem? selected = Activities.FirstOrDefault(item => item.ActivityId == _selectedId) ?? Activities.FirstOrDefault();
        foreach (ActivityItem item in Activities)
        {
            item.IsSelected = ReferenceEquals(item, selected);
        }

        _selectedId = selected?.ActivityId;
        Selected = selected;
        ReloadCardio(prefill);
        OnStateChanged();
        if (prefill)
        {
            Prefill();
        }

        Tick();
    }

    private void OnStateChanged()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(IsPaused));
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(HasRest));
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
        string name = activity.ExerciseName ?? CardioName(activity.Cardio!.Type);
        List<SetItem> sets = [.. activity.Sets.Select((set, number) => ToSetItem(set, number + 1))];
        return new ActivityItem(
            activityId,
            name,
            activity.IsCardio ? CardioDetail(activity) : Context.Formatter.Format(TextKey.ACTIVITY_SETS, Context.Formatter.Count(sets.Count)),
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
                new AsyncCommand(() => AskRemoveActivityAsync(activityId, name))));
    }

    private SetItem ToSetItem(WorkingSet set, int number)
    {
        string numberText = Context.Formatter.Format(TextKey.SET_NUMBER, Context.Formatter.Count(number));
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
        _selectedId = activityId;
        EditingSet = null;
        await ReloadAsync(prefill: true).ConfigureAwait(true);
    }

    private static string FormKey(MeasurementForm form)
    {
        return form switch
        {
            MeasurementForm.WeightAndReps => TextKey.FORM_WEIGHT_REPS,
            MeasurementForm.Reps => TextKey.FORM_REPS,
            MeasurementForm.AssistedReps => TextKey.FORM_ASSISTED,
            MeasurementForm.Duration => TextKey.FORM_DURATION,
            MeasurementForm.WeightAndDuration => TextKey.FORM_WEIGHT_DURATION,
            MeasurementForm.Bodyweight => TextKey.FORM_BODYWEIGHT,
            _ => TextKey.VALUE_ABSENT,
        };
    }
}
