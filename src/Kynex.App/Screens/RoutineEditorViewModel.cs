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
/// The routine editor (R-006, UC-01, UC-02): the user renames and deletes a routine, adds, removes and reorders its
/// strength and cardio activities, and changes the targets and the rest of a strength activity. A routine is separate
/// from each workout, so no change here changes a workout. Each change goes to the store first. The screen then reads the routine again, so it shows only what the
/// store keeps. A remove and a delete ask first. Back returns to Workouts.
/// </summary>
internal sealed class RoutineEditorViewModel : Screen
{
    private Routine? _routine;
    private DisplayUnits _units = DisplayUnits.Default;
    private Guid? _selectedId;

    /// <summary>Initializes a new instance of the <see cref="RoutineEditorViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="routineId">The routine.</param>
    public RoutineEditorViewModel(ScreenContext context, Guid routineId)
        : base(context)
    {
        RoutineId = routineId;
        Entry = new SetEntry(context.Formatter);
        NameSheet = new RoutineNameSheet(context, OnOverlayChanged);
        Picker = ExercisePicker.ForCatalog(
            context,
            ToChoice,
            CardioOptions,
            () => Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED),
            OnOverlayChanged);
        BackCommand = CreateBackCommand();
        RenameCommand = new AsyncCommand(AskNameAsync);
        DeleteCommand = new AsyncCommand(AskDeleteAsync);
        OpenPickerCommand = new AsyncCommand(Picker.OpenAsync);
        SaveTargetCommand = new AsyncCommand(SaveTargetAsync, () => IsStrengthSelected);
        CancelTargetCommand = new AsyncCommand(CancelTargetAsync, () => IsEditingTarget);
        SaveRestCommand = new AsyncCommand(SaveRestAsync, () => IsStrengthSelected);
        UseDefaultRestCommand = new AsyncCommand(() => SetRestAsync(rest: null), () => IsStrengthSelected);
    }

    /// <summary>Gets the routine.</summary>
    public Guid RoutineId { get; }

    /// <summary>Gets the name of the routine.</summary>
    public string TitleText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the activities of the routine in order.</summary>
    public ObservableCollection<ActivityItem> Activities { get; } = [];

    /// <summary>Gets a value indicating whether the routine has no activity.</summary>
    public bool IsEmpty => Activities.Count == 0;

    /// <summary>Gets the activity whose targets and rest the inputs change, or null when the routine has none.</summary>
    public ActivityItem? Selected
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(IsStrengthSelected));
                SaveTargetCommand.RaiseCanExecuteChanged();
                SaveRestCommand.RaiseCanExecuteChanged();
                UseDefaultRestCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether an activity is selected.</summary>
    public bool HasSelection => Selected is not null;

    /// <summary>
    /// Gets a value indicating whether the selected activity is a strength activity. Only a strength activity has
    /// targets and a rest. A cardio activity of a routine has neither.
    /// </summary>
    public bool IsStrengthSelected => Selected is { IsCardio: false };

    /// <summary>Gets the targets of the selected activity, in order.</summary>
    public ObservableCollection<TargetItem> Targets { get; } = [];

    /// <summary>Gets a value indicating whether the selected activity has no target.</summary>
    public bool HasNoTargets => IsStrengthSelected && Targets.Count == 0;

    /// <summary>Gets the message next to the target inputs: why a target is not valid or not saved, or null.</summary>
    public string? TargetStatus
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasTargetStatus));
            }
        }
    }

    /// <summary>Gets a value indicating whether a message shows next to the target inputs.</summary>
    public bool HasTargetStatus => TargetStatus is not null;

    /// <summary>Gets the message next to the rest input: why the rest is not valid or not saved, or null.</summary>
    public string? RestStatus
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasRestStatus));
            }
        }
    }

    /// <summary>Gets a value indicating whether a message shows next to the rest input.</summary>
    public bool HasRestStatus => RestStatus is not null;

    /// <summary>Gets the message next to Delete routine: why the routine is not deleted, or null.</summary>
    public string? DeleteStatus
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasDeleteStatus));
            }
        }
    }

    /// <summary>Gets a value indicating whether a message shows next to Delete routine.</summary>
    public bool HasDeleteStatus => DeleteStatus is not null;

    /// <summary>Gets the activity action whose button takes the focus after a move or a select, or null.</summary>
    public ActivityFocus? FocusRequest { get; private set; }

    /// <summary>Gets the inputs of a target to add, or of the target that they correct.</summary>
    public SetEntry Entry { get; }

    /// <summary>Gets the position of the target that the inputs correct, or null when the inputs add a target.</summary>
    public int? EditingTarget
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsEditingTarget));
                OnPropertyChanged(nameof(SaveTargetLabel));
                OnPropertyChanged(nameof(EntryTitle));
                CancelTargetCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether the inputs correct a target.</summary>
    public bool IsEditingTarget => EditingTarget is not null;

    /// <summary>Gets the label of the target action: Add target, or Save target.</summary>
    public string SaveTargetLabel => Context.Formatter.Format(IsEditingTarget ? TextKey.SAVE_TARGET : TextKey.ADD_TARGET);

    /// <summary>Gets the title of the inputs: the number of the target to add, or of the target that they correct.</summary>
    public string EntryTitle => Context.Formatter.Format(
        TextKey.TARGET_NUMBER,
        Context.Formatter.Count((EditingTarget ?? Targets.Count) + 1));

    /// <summary>Gets or sets the typed rest of the selected activity: seconds or m:ss. Empty text means the default.</summary>
    public string RestText
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the stored rest of the selected activity, or the text that it uses the default.</summary>
    public string RestStateText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the exercise picker.</summary>
    public ExercisePicker Picker { get; }

    /// <summary>Gets a value indicating whether the exercise picker shows.</summary>
    public bool IsPickerOpen => Picker.IsOpen;

    /// <summary>Gets the sheet that asks for the new name.</summary>
    public RoutineNameSheet NameSheet { get; }

    /// <summary>Gets the question that waits for an answer, or null.</summary>
    public Confirmation? Confirmation
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasConfirmation));
                OnOverlayChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether a question shows.</summary>
    public bool HasConfirmation => Confirmation is not null;

    /// <summary>Gets a value indicating whether the editor shows: no question, sheet or picker covers it.</summary>
    public bool ShowsEditor => !HasOverlay;

    /// <inheritdoc/>
    public override bool HasOverlay => Confirmation is not null || NameSheet.IsOpen || Picker.IsOpen;

    /// <summary>Gets the command that goes back to Workouts.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the command that asks for a new name.</summary>
    public AsyncCommand RenameCommand { get; }

    /// <summary>Gets the command that asks to delete the routine.</summary>
    public AsyncCommand DeleteCommand { get; }

    /// <summary>Gets the command that opens the exercise picker.</summary>
    public AsyncCommand OpenPickerCommand { get; }

    /// <summary>Gets the command that adds the typed target, or saves the correction of a target.</summary>
    public AsyncCommand SaveTargetCommand { get; }

    /// <summary>Gets the command that stops the correction of a target and changes nothing.</summary>
    public AsyncCommand CancelTargetCommand { get; }

    /// <summary>Gets the command that saves the typed rest.</summary>
    public AsyncCommand SaveRestCommand { get; }

    /// <summary>Gets the command that removes the rest of the activity, so the exercise or global default applies.</summary>
    public AsyncCommand UseDefaultRestCommand { get; }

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

        await ReloadAsync(fill: true).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public override bool TryCloseOverlay()
    {
        if (Confirmation is not null)
        {
            Confirmation = null;
            return true;
        }

        return NameSheet.Close() || Picker.Close();
    }

    /// <summary>Adds an exercise as the last activity and selects it.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    public async Task AddExerciseAsync(Guid exerciseId)
    {
        Guid activityId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        if (await RunAsync(() => Context.Services.Routines.AddActivityAsync(RoutineId, activityId, exerciseId, ScreenContext.NoCancel), reload: false).ConfigureAwait(true))
        {
            _ = Picker.Close();
            await SelectAsync(activityId).ConfigureAwait(true);
        }
    }

    /// <summary>Adds a cardio activity of a kind as the last activity and selects it.</summary>
    /// <param name="type">The cardio kind.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    public async Task AddCardioAsync(CardioType type)
    {
        Guid activityId = Guid.CreateVersion7(Context.Services.Clock.GetUtcNow());
        if (await RunAsync(() => Context.Services.Routines.AddCardioActivityAsync(RoutineId, activityId, type, ScreenContext.NoCancel), reload: false).ConfigureAwait(true))
        {
            _ = Picker.Close();
            await SelectAsync(activityId).ConfigureAwait(true);
        }
    }

    private static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (T item in items)
        {
            collection.Add(item);
        }
    }

    private void OnOverlayChanged()
    {
        OnPropertyChanged(nameof(IsPickerOpen));
        OnPropertyChanged(nameof(HasOverlay));
        OnPropertyChanged(nameof(ShowsEditor));
    }

    /// <summary>Runs a routine command and shows its outcome.</summary>
    /// <param name="command">The routine command.</param>
    /// <param name="reload">True to read the routine again after the command.</param>
    /// <param name="place">Where the message of a refused change shows: next to the control that caused it.</param>
    /// <returns>True when the store applied the change.</returns>
    private async Task<bool> RunAsync(Func<Task<RoutineCommandResult>> command, bool reload = true, StatusPlace place = StatusPlace.Top)
    {
        RoutineCommandOutcome outcome = (await command().ConfigureAwait(true)).Outcome;
        Show(place, RoutineStatus.For(Context, outcome));
        bool applied = outcome == RoutineCommandOutcome.Applied;
        if (reload)
        {
            await ReloadAsync(fill: applied).ConfigureAwait(true);
        }

        return applied;
    }

    /// <summary>
    /// Shows a message next to the control that caused it, and hides each other message. The status at the top of the
    /// screen can be out of view, so only the activity list and the reads use it (AC-062).
    /// </summary>
    /// <param name="place">Where the message shows.</param>
    /// <param name="message">The message, or null to hide each message.</param>
    private void Show(StatusPlace place, string? message)
    {
        Status = place == StatusPlace.Top ? message : null;
        TargetStatus = place == StatusPlace.Target ? message : null;
        RestStatus = place == StatusPlace.Rest ? message : null;
        DeleteStatus = place == StatusPlace.Delete ? message : null;
    }

    /// <summary>Reads the routine again and shows it.</summary>
    /// <param name="fill">True to fill the target and rest inputs from the stored values.</param>
    /// <returns>A task that completes when the screen shows the routine.</returns>
    private async Task ReloadAsync(bool fill)
    {
        try
        {
            _routine = await Context.Services.Routines.FindAsync(RoutineId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        if (_routine is not { } routine)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        TitleText = routine.Name;
        Replace(Activities, routine.Activities.Select((activity, index) => ToItem(activity, index, routine.Activities.Count)));
        ActivityItem? selected = Activities.FirstOrDefault(item => item.ActivityId == _selectedId) ?? Activities.FirstOrDefault();
        foreach (ActivityItem item in Activities)
        {
            item.IsSelected = ReferenceEquals(item, selected);
        }

        _selectedId = selected?.ActivityId;
        Selected = selected;
        RoutineActivity? activity = routine.Activities.FirstOrDefault(candidate => candidate.Id == _selectedId);
        Entry.Configure(activity?.Form, _units.Weight);
        Replace(Targets, activity?.Targets.Select(ToTarget) ?? []);
        RestStateText = activity?.Rest is { } rest
            ? Context.Formatter.Format(TextKey.REST_IS, Context.Formatter.Duration(rest))
            : Context.Formatter.Format(TextKey.REST_USES_DEFAULT);
        if (fill)
        {
            Entry.Fill(activity?.Targets.Count > 0 ? activity.Targets[^1] : null);
            RestText = activity?.Rest is { } typed ? Context.Formatter.Duration(typed) : string.Empty;
        }

        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasNoTargets));
        OnPropertyChanged(nameof(EntryTitle));
    }

    private async Task SelectAsync(Guid activityId)
    {
        _selectedId = activityId;
        EditingTarget = null;
        Show(StatusPlace.Top, message: null);
        await ReloadAsync(fill: true).ConfigureAwait(true);
    }

    private ActivityItem ToItem(RoutineActivity activity, int index, int count)
    {
        Guid activityId = activity.Id;
        string name = activity.Exercise is { } exercise
            ? Context.Formatter.ExerciseName(exercise)
            : CardioNames.Of(Context.Formatter, activity.CardioType!.Value);
        return new ActivityItem(
            activityId,
            name,
            activity.IsCardio
                ? Context.Formatter.Format(TextKey.FORM_CARDIO)
                : Context.Formatter.Format(TextKey.ROUTINE_TARGETS, Context.Formatter.Count(activity.Targets.Count)),
            activity.IsCardio,
            [],
            (
                Context.Formatter.Format(TextKey.SELECT_ACTIVITY_NAME, name),
                Context.Formatter.Format(TextKey.MOVE_UP_NAME, name),
                Context.Formatter.Format(TextKey.MOVE_DOWN_NAME, name),
                Context.Formatter.Format(TextKey.REMOVE_ACTIVITY_NAME, name)),
            (
                new AsyncCommand(async () =>
                {
                    await SelectAsync(activityId).ConfigureAwait(true);
                    RequestFocus(activityId, ActivityAction.Select);
                }),
                new AsyncCommand(() => MoveAsync(activityId, index - 1, count), () => index > 0),
                new AsyncCommand(() => MoveAsync(activityId, index + 1, count), () => index < count - 1),
                new AsyncCommand(() => AskRemoveActivityAsync(activityId, name))));
    }

    /// <summary>Moves an activity, then gives the focus to the same move button, or to the other one at an end of the list.</summary>
    /// <param name="activityId">The activity.</param>
    /// <param name="position">The new position.</param>
    /// <param name="count">The number of activities.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    private async Task MoveAsync(Guid activityId, int position, int count)
    {
        bool up = position < Activities.IndexOf(Activities.First(item => item.ActivityId == activityId));
        if (await RunAsync(() => Context.Services.Routines.MoveActivityAsync(RoutineId, activityId, position, ScreenContext.NoCancel)).ConfigureAwait(true))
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

            RequestFocus(activityId, action);
        }
    }

    private void RequestFocus(Guid activityId, ActivityAction action)
    {
        FocusRequest = new ActivityFocus(activityId, action);
        OnPropertyChanged(nameof(FocusRequest));
    }

    private TargetItem ToTarget(SetMeasurement target, int index)
    {
        string number = Context.Formatter.Format(TextKey.TARGET_NUMBER, Context.Formatter.Count(index + 1));
        return new TargetItem(
            number,
            Context.Formatter.SetValues(target, _units.Weight),
            Context.Formatter.Format(TextKey.CORRECT_TARGET_NAME, number),
            Context.Formatter.Format(TextKey.REMOVE_TARGET_NAME, number),
            new AsyncCommand(() =>
            {
                EditingTarget = index;
                Show(StatusPlace.Top, message: null);
                Entry.Fill(target);
                return Task.CompletedTask;
            }),
            new AsyncCommand(() =>
            {
                Confirmation = Ask(TextKey.REMOVE_TARGET_TITLE, TextKey.REMOVE_TARGET_MESSAGE, TextKey.CONFIRM_REMOVE_TARGET, () => RemoveTargetAsync(index), number);
                return Task.CompletedTask;
            }));
    }

    private async Task SaveTargetAsync()
    {
        if (CurrentActivity() is not { } activity)
        {
            return;
        }

        if (!Entry.TryRead(out SetMeasurement? measurement))
        {
            Show(StatusPlace.Target, Context.Formatter.Format(TextKey.STATUS_INVALID_SET));
            return;
        }

        List<SetMeasurement> targets = [.. activity.Targets];
        if (EditingTarget is { } index && index < targets.Count)
        {
            targets[index] = measurement;
        }
        else
        {
            targets.Add(measurement);
        }

        if (await RunAsync(() => Context.Services.Routines.SetTargetsAsync(RoutineId, activity.Id, targets, ScreenContext.NoCancel), reload: false, StatusPlace.Target).ConfigureAwait(true))
        {
            EditingTarget = null;
            await ReloadAsync(fill: true).ConfigureAwait(true);
        }
    }

    private async Task RemoveTargetAsync(int index)
    {
        if (CurrentActivity() is not { } activity || index >= activity.Targets.Count)
        {
            return;
        }

        List<SetMeasurement> targets = [.. activity.Targets];
        targets.RemoveAt(index);
        EditingTarget = null;
        _ = await RunAsync(() => Context.Services.Routines.SetTargetsAsync(RoutineId, activity.Id, targets, ScreenContext.NoCancel), place: StatusPlace.Target).ConfigureAwait(true);
    }

    private Task CancelTargetAsync()
    {
        EditingTarget = null;
        Show(StatusPlace.Top, message: null);
        RoutineActivity? activity = CurrentActivity();
        Entry.Fill(activity?.Targets.Count > 0 ? activity.Targets[^1] : null);
        return Task.CompletedTask;
    }

    private Task SaveRestAsync()
    {
        if (string.IsNullOrWhiteSpace(RestText))
        {
            return SetRestAsync(rest: null);
        }

        if (!Context.Formatter.TryParseDuration(RestText, out TimeSpan rest) || rest > RestTimer.Maximum)
        {
            Show(StatusPlace.Rest, Context.Formatter.Format(TextKey.STATUS_INVALID_REST));
            return Task.CompletedTask;
        }

        return SetRestAsync(rest);
    }

    private async Task SetRestAsync(TimeSpan? rest)
    {
        if (CurrentActivity() is not { } activity)
        {
            return;
        }

        _ = await RunAsync(() => Context.Services.Routines.SetActivityRestAsync(RoutineId, activity.Id, rest, ScreenContext.NoCancel), place: StatusPlace.Rest).ConfigureAwait(true);
    }

    private RoutineActivity? CurrentActivity()
    {
        return _routine?.Activities.FirstOrDefault(candidate => candidate.Id == _selectedId);
    }

    private Task AskRemoveActivityAsync(Guid activityId, string name)
    {
        Confirmation = Ask(
            TextKey.REMOVE_ROUTINE_ACTIVITY_TITLE,
            TextKey.REMOVE_ROUTINE_ACTIVITY_MESSAGE,
            TextKey.CONFIRM_REMOVE_ROUTINE_ACTIVITY,
            async () =>
            {
                if (_selectedId == activityId)
                {
                    _selectedId = null;
                    EditingTarget = null;
                }

                _ = await RunAsync(() => Context.Services.Routines.RemoveActivityAsync(RoutineId, activityId, ScreenContext.NoCancel), reload: false).ConfigureAwait(true);
                await ReloadAsync(fill: true).ConfigureAwait(true);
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

    private ExerciseChoice ToChoice(ExerciseDefinition exercise)
    {
        Guid exerciseId = exercise.Id;
        string name = Context.Formatter.ExerciseName(exercise);
        return new ExerciseChoice(
            name,
            Context.Formatter.Format(ActiveWorkoutViewModel.FormKey(exercise.Form)),
            Context.Formatter.Format(TextKey.ADD_ACTIVITY_NAME, name),
            new AsyncCommand(() => AddExerciseAsync(exerciseId)));
    }

    private IEnumerable<ExerciseChoice> CardioOptions()
    {
        return Enum.GetValues<CardioType>().Select(type =>
        {
            string name = CardioNames.Of(Context.Formatter, type);
            return new ExerciseChoice(
                name,
                Context.Formatter.Format(TextKey.FORM_CARDIO),
                Context.Formatter.Format(TextKey.ADD_ACTIVITY_NAME, name),
                new AsyncCommand(() => AddCardioAsync(type)));
        });
    }

    private Task AskNameAsync()
    {
        NameSheet.Show(
            Context.Formatter.Format(TextKey.RENAME_ROUTINE),
            Context.Formatter.Format(TextKey.SAVE_NAME),
            TitleText,
            RenameAsync);
        return Task.CompletedTask;
    }

    private async Task<string?> RenameAsync(string name)
    {
        RoutineCommandOutcome outcome = (await Context.Services.Routines.RenameAsync(RoutineId, name, ScreenContext.NoCancel).ConfigureAwait(true)).Outcome;
        string? error = RoutineStatus.For(Context, outcome);
        if (error is null)
        {
            Show(StatusPlace.Top, message: null);
            await ReloadAsync(fill: false).ConfigureAwait(true);
        }

        return error;
    }

    private Task AskDeleteAsync()
    {
        Confirmation = Confirmation.Destructive(
            Context.Formatter.Format(TextKey.DELETE_ROUTINE_TITLE, TitleText),
            Context.Formatter.Format(TextKey.DELETE_ROUTINE_MESSAGE),
            Context.Formatter.Format(TextKey.CONFIRM_DELETE_ROUTINE),
            Context.Formatter.Format(TextKey.CANCEL),
            () => Confirmation = null,
            DeleteAsync);
        return Task.CompletedTask;
    }

    private async Task DeleteAsync()
    {
        RoutineCommandOutcome outcome = (await Context.Services.Routines.DeleteAsync(RoutineId, ScreenContext.NoCancel).ConfigureAwait(true)).Outcome;
        Show(StatusPlace.Delete, RoutineStatus.For(Context, outcome));
        if (outcome == RoutineCommandOutcome.Applied)
        {
            _ = await Context.Navigator.GoBackAsync().ConfigureAwait(true);
        }
    }

    /// <summary>The places where a message shows.</summary>
    private enum StatusPlace
    {
        /// <summary>The top of the screen, over the activity list.</summary>
        Top = 0,

        /// <summary>Next to the target inputs.</summary>
        Target = 1,

        /// <summary>Next to the rest input.</summary>
        Rest = 2,

        /// <summary>Next to Delete routine.</summary>
        Delete = 3,
    }
}
