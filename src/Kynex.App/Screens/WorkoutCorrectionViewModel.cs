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
/// The correction of a finished workout (R9): its date and times, its notes, its exercises, its sets and its cardio
/// values. Each save is one correction: the store commits it and adds one to the revision of the workout. The screen
/// then reads the workout again, so it shows only what the store keeps. A remove asks first. Back returns to the
/// detail, which reads the workout again.
/// </summary>
internal sealed class WorkoutCorrectionViewModel : Screen
{
    private static readonly Dictionary<SessionCommandOutcome, string> s_statusKeys = new()
    {
        [SessionCommandOutcome.StoreFailed] = TextKey.STATUS_SAVE_FAILED,
        [SessionCommandOutcome.InvalidTime] = TextKey.STATUS_INVALID_TIME,
        [SessionCommandOutcome.NotesTooLong] = TextKey.STATUS_NOTES_TOO_LONG,
    };

    private WorkoutSession? _session;
    private Guid? _openActionsId;
    private DisplayUnits _units = DisplayUnits.Default;
    private Guid? _selectedId;

    /// <summary>Initializes a new instance of the <see cref="WorkoutCorrectionViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="sessionId">The finished workout.</param>
    public WorkoutCorrectionViewModel(ScreenContext context, Guid sessionId)
        : base(context)
    {
        SessionId = sessionId;
        Entry = new SetEntry(context.Formatter);
        Cardio = new CardioValuesEntry(context.Formatter);
        SaveTimesCommand = new AsyncCommand(SaveTimesAsync);
        SaveNotesCommand = new AsyncCommand(SaveNotesAsync);
        SaveSetCommand = new AsyncCommand(SaveSetAsync, () => IsStrengthSelected);
        CancelEditCommand = new AsyncCommand(CancelEditAsync, () => IsCorrecting);
        SaveCardioCommand = new AsyncCommand(SaveCardioAsync, () => IsCardioSelected);
        Picker = ExercisePicker.ForCatalog(
            Context,
            AddExerciseAsync,
            AddCardioAsync,
            () => Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED),
            OnPickerOpenChanged);
        OpenPickerCommand = new AsyncCommand(Picker.OpenAsync);
        BackCommand = CreateBackCommand();
    }

    /// <summary>Gets the workout.</summary>
    public Guid SessionId { get; }

    /// <summary>Gets or sets the typed date of the start, in the short date format of the locale.</summary>
    public string DateText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets the typed start time, in 24-hour time.</summary>
    public string StartText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets the typed end time, in 24-hour time. An end at or before the start is on the next day.</summary>
    public string EndText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets the typed notes.</summary>
    public string NotesText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the activities in order.</summary>
    public ObservableCollection<ActivityItem> Activities { get; } = [];

    /// <summary>Gets the move button that takes the focus after a move, or null.</summary>
    public ActivityFocus? FocusRequest { get; private set; }

    /// <summary>Gets the activity that the inputs correct, or null when the workout has none.</summary>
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
                OnPropertyChanged(nameof(IsStrengthSelected));
                OnPropertyChanged(nameof(IsCardioSelected));
                SaveSetCommand.RaiseCanExecuteChanged();
                SaveCardioCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether the selected activity is a strength exercise.</summary>
    public bool IsStrengthSelected => Selected is { IsCardio: false };

    /// <summary>Gets a value indicating whether the selected activity is cardio.</summary>
    public bool IsCardioSelected => Selected is { IsCardio: true };

    /// <summary>Gets a value indicating whether the workout has no activity.</summary>
    public bool IsEmpty => Activities.Count == 0;

    /// <summary>Gets a value indicating whether the selected strength exercise has no set.</summary>
    public bool HasNoSets => Selected is { IsCardio: false, Sets.Count: 0 };

    /// <summary>Gets the inputs of a set to add, or of the set that they correct.</summary>
    public SetEntry Entry { get; }

    /// <summary>Gets the inputs of the values of the selected cardio block.</summary>
    public CardioValuesEntry Cardio { get; }

    /// <summary>Gets the set that the inputs correct, or null when the inputs add a set.</summary>
    public SetItem? EditingSet
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsCorrecting));
                OnPropertyChanged(nameof(SaveSetLabel));
                OnPropertyChanged(nameof(EntryTitle));
                CancelEditCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether the inputs correct a set.</summary>
    public bool IsCorrecting => EditingSet is not null;

    /// <summary>Gets the label of the set action: Add set, or Save correction.</summary>
    public string SaveSetLabel => Context.Formatter.Format(IsCorrecting ? TextKey.SAVE_CORRECTION : TextKey.ADD_SET);

    /// <summary>Gets the title of the inputs: the number of the set to add, or the set that the inputs correct.</summary>
    public string EntryTitle => EditingSet is { } set
        ? Context.Formatter.Format(TextKey.CORRECTING_SET, set.Number)
        : Context.Formatter.Format(TextKey.SET_NUMBER, Context.Formatter.Count((Selected?.Sets.Count ?? 0) + 1));

    /// <summary>Gets the question that waits for an answer, or null.</summary>
    public Confirmation? Confirmation
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasConfirmation));
                OnPropertyChanged(nameof(ShowsForm));
            }
        }
    }

    /// <summary>Gets a value indicating whether a question shows.</summary>
    public bool HasConfirmation => Confirmation is not null;

    /// <summary>Gets the exercise picker.</summary>
    public ExercisePicker Picker { get; }

    /// <summary>Gets a value indicating whether the exercise picker shows.</summary>
    public bool IsPickerOpen => Picker.IsOpen;

    /// <summary>Gets a value indicating whether the form shows: no question and no picker covers it.</summary>
    public bool ShowsForm => Confirmation is null && !IsPickerOpen;

    /// <inheritdoc/>
    public override bool HasOverlay => !ShowsForm;

    /// <summary>Gets the command that saves the typed date and times.</summary>
    public AsyncCommand SaveTimesCommand { get; }

    /// <summary>Gets the command that saves the typed notes.</summary>
    public AsyncCommand SaveNotesCommand { get; }

    /// <summary>Gets the command that adds the typed set, or saves the correction of a set.</summary>
    public AsyncCommand SaveSetCommand { get; }

    /// <summary>Gets the command that stops the correction of a set and changes nothing.</summary>
    public AsyncCommand CancelEditCommand { get; }

    /// <summary>Gets the command that saves the typed cardio values.</summary>
    public AsyncCommand SaveCardioCommand { get; }

    /// <summary>Gets the command that opens the exercise picker.</summary>
    public AsyncCommand OpenPickerCommand { get; }

    /// <summary>Gets the command that goes back to the detail.</summary>
    public AsyncCommand BackCommand { get; }

    private WorkoutCorrectionCommands Corrections => Context.Services.Sessions.Corrections;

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

        if (await ReloadAsync(prefill: true).ConfigureAwait(true))
        {
            FillTimes();
            FillNotes();
        }
    }

    /// <inheritdoc/>
    public override bool TryCloseOverlay()
    {
        if (Confirmation is not null)
        {
            Confirmation = null;
            return true;
        }

        return Picker.Close();
    }

    /// <summary>Adds a forgotten strength exercise as the last activity and selects it.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    public async Task AddExerciseAsync(Guid exerciseId)
    {
        Guid activityId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        await AddActivityAsync(activityId, () => Corrections.AddActivityAsync(SessionId, activityId, exerciseId, ScreenContext.NoCancel)).ConfigureAwait(true);
    }

    /// <summary>Adds a forgotten cardio block as the last activity and selects it.</summary>
    /// <param name="type">The kind of cardio.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    public async Task AddCardioAsync(CardioType type)
    {
        Guid activityId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        await AddActivityAsync(activityId, () => Corrections.AddCardioActivityAsync(SessionId, activityId, type, ScreenContext.NoCancel)).ConfigureAwait(true);
    }

    private static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (T item in items)
        {
            collection.Add(item);
        }
    }

    private async Task AddActivityAsync(Guid activityId, Func<Task<SessionCommandResult>> command)
    {
        if (await RunAsync(command, reload: false).ConfigureAwait(true))
        {
            _selectedId = activityId;
            EditingSet = null;
            _ = Picker.Close();
            _ = await ReloadAsync(prefill: true).ConfigureAwait(true);
        }
    }

    private async Task SaveTimesAsync()
    {
        if (_session is not { } session || !TypedWorkoutTimes.TryRead(Context, session, (DateText, StartText, EndText), out DateTimeOffset start, out DateTimeOffset end))
        {
            Status = Context.Formatter.Format(TextKey.STATUS_INVALID_TIME);
            return;
        }

        if (await RunAsync(() => Corrections.MoveTimesAsync(SessionId, start, end, ScreenContext.NoCancel)).ConfigureAwait(true))
        {
            FillTimes();
        }
    }

    private async Task SaveNotesAsync()
    {
        if (await RunAsync(() => Corrections.ReplaceNotesAsync(SessionId, NotesText, ScreenContext.NoCancel)).ConfigureAwait(true))
        {
            FillNotes();
        }
    }

    private async Task SaveSetAsync()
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
            if (await RunAsync(() => Corrections.CorrectSetAsync(SessionId, editing.SetId, measurement, ScreenContext.NoCancel), reload: false).ConfigureAwait(true))
            {
                EditingSet = null;
                _ = await ReloadAsync(prefill: true).ConfigureAwait(true);
            }

            return;
        }

        Guid setId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        _ = await RunAsync(() => Corrections.AddSetAsync(SessionId, selected.ActivityId, setId, measurement, ScreenContext.NoCancel)).ConfigureAwait(true);
    }

    private Task CancelEditAsync()
    {
        EditingSet = null;
        Status = null;
        Prefill();
        return Task.CompletedTask;
    }

    /// <summary>Runs a correction and shows its outcome.</summary>
    /// <param name="command">The correction.</param>
    /// <param name="reload">True to read the workout again after the correction.</param>
    /// <returns>True when the store applied the correction.</returns>
    private async Task<bool> RunAsync(Func<Task<SessionCommandResult>> command, bool reload = true)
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

        bool applied = outcome == SessionCommandOutcome.Applied;
        Status = applied ? null : StatusFor(outcome);
        if (reload)
        {
            _ = await ReloadAsync(prefill: applied).ConfigureAwait(true);
        }

        return applied;
    }

    private string StatusFor(SessionCommandOutcome outcome)
    {
        return Context.Formatter.Format(s_statusKeys.GetValueOrDefault(outcome, TextKey.STATUS_NOT_APPLIED));
    }

    private async Task SaveCardioAsync()
    {
        if (Selected is not { IsCardio: true } selected)
        {
            return;
        }

        if (Cardio.CreateSave(Corrections, SessionId, selected.ActivityId) is not { } save)
        {
            RejectInput(Context.Formatter.Format(TextKey.STATUS_INVALID_CARDIO_CORRECTION));
            return;
        }

        _ = await RunAsync(save).ConfigureAwait(true);
    }

    /// <summary>Reads the workout again and shows it.</summary>
    /// <param name="prefill">True to fill the set and cardio inputs from the stored values.</param>
    /// <returns>True when the store gave the workout.</returns>
    private async Task<bool> ReloadAsync(bool prefill)
    {
        try
        {
            _session = await Context.Services.Sessions.FindAsync(SessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return false;
        }

        if (_session is not { } session)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return false;
        }

        Replace(Activities, session.Activities.Select((activity, index) => ToItem(activity, index, session.Activities.Count)));
        ActivityItem? selected = Activities.FirstOrDefault(item => item.ActivityId == _selectedId) ?? Activities.FirstOrDefault();
        foreach (ActivityItem item in Activities)
        {
            item.IsSelected = ReferenceEquals(item, selected);
        }

        _selectedId = selected?.ActivityId;
        Selected = selected;
        SessionActivity? activity = selected is null ? null : session.Activities.First(candidate => candidate.Id == selected.ActivityId);
        Entry.Configure(activity is { IsCardio: false } ? activity.Form : null, _units.Weight);
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasNoSets));
        OnPropertyChanged(nameof(EntryTitle));
        Cardio.Configure(_units.Distance);
        if (prefill)
        {
            Prefill();
            if (activity is { IsCardio: true })
            {
                Cardio.Fill(activity.Cardio);
            }
        }

        return true;
    }

    private void FillTimes()
    {
        if (_session is not { } session)
        {
            return;
        }

        (DateText, StartText, EndText) = TypedWorkoutTimes.Show(Context, session);
    }

    private void FillNotes()
    {
        NotesText = _session?.Notes ?? string.Empty;
    }

    /// <summary>Fills the set inputs from the last set of the selected strength exercise.</summary>
    private void Prefill()
    {
        SessionActivity? activity = Selected is { } selected ? _session?.Activities.FirstOrDefault(candidate => candidate.Id == selected.ActivityId) : null;
        if (activity is { IsCardio: false })
        {
            Entry.Fill(activity.Sets.Count > 0 ? activity.Sets[^1].Measurement : null);
        }
    }

    private ActivityItem ToItem(SessionActivity activity, int index, int count)
    {
        Guid activityId = activity.Id;
        string name = Context.Formatter.ExerciseName(activity) ?? CardioNames.Of(Context.Formatter, activity.Cardio!.Type);
        List<SetItem> sets = [.. activity.Sets.Select((set, number) => ToSetItem(set, number + 1))];
        return new ActivityItem(
            activityId,
            name,
            activity.IsCardio ? Context.Formatter.Format(TextKey.FORM_CARDIO) : Context.Formatter.Count(sets.Count),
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
                new AsyncCommand(() => MoveAsync(activityId, index - 1, count), () => index > 0),
                new AsyncCommand(() => MoveAsync(activityId, index + 1, count), () => index < count - 1),
                new AsyncCommand(() => AskRemoveActivityAsync(activityId, name))))
        {
            // The menu stays open when a move makes new rows, so the focus can stay on the move button.
            IsActionsOpen = activityId == _openActionsId,
            ActionsName = Context.Formatter.Format(TextKey.ACTIONS_NAME, name),
            ToggleActionsCommand = new AsyncCommand(() =>
            {
                _openActionsId = ActivityItem.ToggleActions(Activities, activityId);
                return Task.CompletedTask;
            }),
        };
    }

    /// <summary>Moves an activity, then gives the focus to the same move button, or to the other one at an end of the list.</summary>
    /// <param name="activityId">The activity.</param>
    /// <param name="position">The new position.</param>
    /// <param name="count">The number of activities.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    private async Task MoveAsync(Guid activityId, int position, int count)
    {
        bool up = position < Activities.IndexOf(Activities.First(item => item.ActivityId == activityId));
        if (await RunAsync(() => Corrections.MoveActivityAsync(SessionId, activityId, position, ScreenContext.NoCancel)).ConfigureAwait(true))
        {
            ActivityAction action = up ? ActivityAction.MoveUp : ActivityAction.MoveDown;
            if (position == 0)
            {
                action = ActivityAction.MoveDown;
            }
            else if (position == count - 1)
            {
                action = ActivityAction.MoveUp;
            }
            FocusRequest = new ActivityFocus(activityId, action);
            OnPropertyChanged(nameof(FocusRequest));
        }
    }

    private SetItem ToSetItem(WorkingSet set, int number)
    {
        string numberText = SessionText.SetNumber(Context, set, number);
        SetItem? item = null;
        item = new SetItem(
            set.Id,
            numberText,
            Context.Formatter.SetValues(set.Measurement, _units.Weight),
            Context.Formatter.Format(TextKey.CORRECT_SET_NAME, numberText, Context.Formatter.SetValues(set.Measurement, _units.Weight)),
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
                    async () =>
                    {
                        if (EditingSet?.SetId == set.Id)
                        {
                            EditingSet = null;
                        }

                        _ = await RunAsync(() => Corrections.RemoveSetAsync(SessionId, set.Id, ScreenContext.NoCancel)).ConfigureAwait(true);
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
            async () =>
            {
                if (_selectedId == activityId)
                {
                    _selectedId = null;
                    EditingSet = null;
                }

                _ = await RunAsync(() => Corrections.RemoveActivityAsync(SessionId, activityId, ScreenContext.NoCancel)).ConfigureAwait(true);
            },
            name);
        return Task.CompletedTask;
    }

    private Confirmation Ask(string titleKey, string messageKey, string confirmKey, Func<Task> action, string name)
    {
        return Confirmation.Destructive(
            Context.Formatter.Format(titleKey, name),
            Context.Formatter.Format(messageKey, name),
            Context.Formatter.Format(confirmKey),
            Context.Formatter.Format(TextKey.CANCEL),
            () => Confirmation = null,
            action);
    }

    private async Task SelectAsync(Guid activityId)
    {
        _selectedId = activityId;
        EditingSet = null;
        _ = await ReloadAsync(prefill: true).ConfigureAwait(true);
    }

    private void OnPickerOpenChanged()
    {
        OnPropertyChanged(nameof(IsPickerOpen));
        OnPropertyChanged(nameof(ShowsForm));
    }
}
