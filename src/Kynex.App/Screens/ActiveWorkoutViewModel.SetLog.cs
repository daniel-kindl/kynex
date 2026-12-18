using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The set log of the current strength exercise: the done sets, the current set, the planned sets and the way on after
/// the last planned set. A planned set is a plan and never a record, so it has no check and no values of a recorded set.
/// </summary>
internal sealed partial class ActiveWorkoutViewModel
{
    private Guid? _openSetId;
    private int _savingNumber;

    /// <summary>Gets the inputs of the open done set. They are apart from <see cref="Entry"/>, so the current set keeps what the user typed.</summary>
    public SetEntry Editor { get; }

    /// <summary>Gets the done set that is open in place, or null. Only one is open at a time.</summary>
    public SetItem? OpenSet
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasOpenSet));
                OnPropertyChanged(nameof(HasOverlay));
                OnPropertyChanged(nameof(ShowsCurrentSet));
                OnPropertyChanged(nameof(ShowsCollapsedSet));
                CompleteSetCommand.RaiseCanExecuteChanged();
                CloseOpenSetCommand.RaiseCanExecuteChanged();
                Timed.StartCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether a done set is open.</summary>
    public bool HasOpenSet => OpenSet is not null;

    /// <summary>Gets a value indicating whether the current set shows as a card.</summary>
    public bool ShowsCurrentSet => IsStrengthSelected && !HasOpenSet;

    /// <summary>Gets a value indicating whether the current set shows as one line, because a done set is open.</summary>
    public bool ShowsCollapsedSet => IsStrengthSelected && HasOpenSet;

    /// <summary>Gets the text of the collapsed current set, such as "Set 3 · in progress".</summary>
    public string CollapsedSetText => Context.Formatter.Format(TextKey.SET_IN_PROGRESS, EntryTitle);

    /// <summary>Gets the heading of the current set: its number.</summary>
    public string EntryTitle => Context.Formatter.Format(TextKey.SET_NUMBER, Context.Formatter.Count((Selected?.Sets.Count ?? 0) + 1));

    /// <summary>Gets the position of the current exercise, such as "Exercise 1 of 3".</summary>
    public string PositionText
    {
        get
        {
            int index = Selected is { } selected ? Activities.IndexOf(selected) : -1;
            return index < 0 ? string.Empty : Context.Formatter.Format(TextKey.EXERCISE_POSITION, Context.Formatter.Count(index + 1), Context.Formatter.Count(Activities.Count));
        }
    }

    /// <summary>Gets a value indicating whether the current exercise has a recorded set.</summary>
    public bool HasDoneSets => Selected is { IsCardio: false, Sets.Count: > 0 };

    /// <summary>Gets the planned sets after the current one, as gray rows.</summary>
    public ObservableCollection<PlannedSetItem> PlannedSets { get; } = [];

    /// <summary>Gets a value indicating whether planned sets show.</summary>
    public bool HasPlannedSets => PlannedSets.Count > 0;

    /// <summary>Gets a value indicating whether the store saves a set. The set shows as saved only after the store commits it.</summary>
    public bool IsSaving
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(CompleteSetLabel));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the store writes a change of the set log: a new set, a correction or a delete.
    /// While it does, no done set opens, and Complete set, Next, Finish, Save and the cardio inputs are off, so no draft is lost to
    /// the reload that follows.
    /// </summary>
    public bool IsWriting
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasOverlay));
                OnPropertyChanged(nameof(CanToggleWarmup));
                Entry.IsLocked = value || Timed.IsBusy;
                Editor.IsLocked = value;
                CompleteSetCommand.RaiseCanExecuteChanged();
                Timed.StartCommand.RaiseCanExecuteChanged();
                Timed.StopCommand.RaiseCanExecuteChanged();
                NextStepCommand.RaiseCanExecuteChanged();
                SaveCardioCommand.RaiseCanExecuteChanged();
                FinishCommand.RaiseCanExecuteChanged();
                CloseOpenSetCommand.RaiseCanExecuteChanged();
                DiscardCommand.RaiseCanExecuteChanged();
                OpenPickerCommand.RaiseCanExecuteChanged();
                foreach (ActivityItem activity in Activities)
                {
                    activity.SelectCommand.RaiseCanExecuteChanged();
                }

                foreach (SetItem item in Selected?.Sets ?? [])
                {
                    item.EditCommand.RaiseCanExecuteChanged();
                    item.RemoveCommand.RaiseCanExecuteChanged();
                    item.SaveCommand?.RaiseCanExecuteChanged();
                }
            }
        }
    }

    /// <summary>Gets the label of the primary action: Complete set, or Saving set N while the store commits.</summary>
    public string CompleteSetLabel => IsSaving
        ? Context.Formatter.Format(TextKey.SAVING_SET, Context.Formatter.Count(_savingNumber))
        : Context.Formatter.Format(TextKey.COMPLETE_SET);

    /// <summary>Gets a value indicating whether the Next or Finish button shows: the exercise has targets and all of them are done.</summary>
    public bool ShowsNextStep => Selected is { IsPlanDone: true };

    /// <summary>Gets a value indicating whether the block after the current set has content.</summary>
    public bool IsAheadVisible => HasPlannedSets || ShowsNextStep;

    /// <summary>Gets the label of the Next or Finish button: the next activity, or Finish workout on the last one.</summary>
    public string NextStepLabel => NextActivity is { } next
        ? Context.Formatter.Format(TextKey.NEXT_ACTIVITY, next.Name)
        : Context.Formatter.Format(TextKey.FINISH_WORKOUT);

    /// <summary>Gets the command that closes the open set and changes nothing.</summary>
    public AsyncCommand CloseOpenSetCommand { get; }

    /// <summary>Gets the command of the Next or Finish button.</summary>
    public AsyncCommand NextStepCommand { get; }

    /// <summary>
    /// The activity that Next selects: the one after the current activity. After a cardio block, it is the first later
    /// activity that is not done, so a cardio block that already stopped is not offered again.
    /// </summary>
    private ActivityItem? NextActivity
    {
        get
        {
            int index = Selected is { } selected ? Activities.IndexOf(selected) : -1;
            if (index < 0)
            {
                return null;
            }

            bool skipsDone = Selected is { IsCardio: true };
            for (int next = index + 1; next < Activities.Count; next++)
            {
                if (!skipsDone || !Activities[next].IsDone)
                {
                    return Activities[next];
                }
            }

            for (int earlier = 0; skipsDone && earlier < index; earlier++)
            {
                // A cardio block before the current one that did not stop is still left to log. A strength exercise before it is not,
                // because the user moved on, so a cardio block at the end can still end the workout.
                if (Activities[earlier].IsCardio && !Activities[earlier].IsDone)
                {
                    return Activities[earlier];
                }
            }

            return null;
        }
    }

    private string SetsDetail(int done, int targets)
    {
        return targets == 0
            ? Context.Formatter.Count(done)
            : Context.Formatter.Format(targets == 1 ? TextKey.PROGRESS_SETS_ONE : TextKey.PROGRESS_SETS, Context.Formatter.Count(done), Context.Formatter.Count(targets));
    }

    /// <summary>Opens a done set in place, or closes the open one when the id is null.</summary>
    /// <param name="id">The set, or null.</param>
    private void SetOpen(Guid? id)
    {
        _openSetId = id;
        ApplyOpenSet();
    }

    /// <summary>Marks the open set among the sets of the current activity. A reload makes new items, so the id keeps the state.</summary>
    private void ApplyOpenSet()
    {
        SetItem? open = _openSetId is { } id ? Selected?.Sets.FirstOrDefault(set => set.SetId == id) : null;
        if (open is null)
        {
            _openSetId = null;
        }

        foreach (SetItem item in Selected?.Sets ?? [])
        {
            item.IsOpen = ReferenceEquals(item, open);
        }

        OpenSet = open;
    }

    /// <summary>Builds the planned sets and tells the view what changed after a reload.</summary>
    private void RefreshSetLog()
    {
        RefreshPlannedSets();
        OnPropertyChanged(nameof(EntryTitle));
        OnPropertyChanged(nameof(CollapsedSetText));
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(HasDoneSets));
        OnPropertyChanged(nameof(HasPlannedSets));
        OnPropertyChanged(nameof(ShowsCurrentSet));
        OnPropertyChanged(nameof(ShowsCollapsedSet));
        OnPropertyChanged(nameof(ShowsNextStep));
        OnPropertyChanged(nameof(IsAheadVisible));
        OnPropertyChanged(nameof(NextStepLabel));
        OnPropertyChanged(nameof(ShowsCardioNextStep));
        NextStepCommand.RaiseCanExecuteChanged();
    }

    /// <summary>
    /// Builds the planned sets from the targets after the current set. They follow the values in the inputs at once, as the
    /// carry-forward rule says, so the ghosts show what the next sets will offer. Each field has its own reference: the
    /// entry when the user changed it and it reads, else the last working set. A warm-up is no reference.
    /// </summary>
    private void RefreshPlannedSets()
    {
        SessionActivity? activity = Selected is { IsCardio: false } selected ? _session?.Activities.FirstOrDefault(candidate => candidate.Id == selected.ActivityId) : null;
        Replace(
            PlannedSets,
            activity is null
                ? []
                : Entry.CarriedTargets(activity, IsWarmup).Skip(activity.Sets.Count + 1).Select((target, index) =>
                {
                    string number = Context.Formatter.Format(TextKey.SET_NUMBER, Context.Formatter.Count(activity.Sets.Count + 2 + index));
                    string values = Context.Formatter.SetValues(target, _units.Weight);
                    return new PlannedSetItem(number, values, Context.Formatter.Format(TextKey.PLANNED_SET_NAME, number, values));
                }));
        OnPropertyChanged(nameof(HasPlannedSets));
        OnPropertyChanged(nameof(IsAheadVisible));
    }

    private Task ToggleSetAsync(WorkingSet set)
    {
        if (_openSetId == set.Id)
        {
            SetOpen(id: null);
        }
        else
        {
            Status = null;
            ClearInputStatus();
            Editor.Fill(set.Measurement);
            SetOpen(set.Id);
        }

        return Task.CompletedTask;
    }

    private async Task SaveSetAsync(Guid setId)
    {
        if (!Editor.TryRead(out SetMeasurement? measurement))
        {
            RejectInput(Context.Formatter.Format(TextKey.STATUS_INVALID_SET));
            return;
        }

        IsWriting = true;
        try
        {
            if (await RunAsync(() => Context.Services.Sessions.CorrectSetAsync(SessionId, setId, measurement, ScreenContext.NoCancel), reload: false).ConfigureAwait(true))
            {
                _openSetId = null;
                await ReloadAsync(prefill: false).ConfigureAwait(true);
                if (Entry.IsUntouched)
                {
                    // An offer that the user did not change follows the corrected set. A real draft stays.
                    Prefill();
                }
            }
        }
        finally
        {
            IsWriting = false;
        }
    }

    private Task NextStepAsync()
    {
        // Selecting and finishing save the typed cardio values first, and stay on the block when one is not valid.
        return NextActivity is { } next ? SelectAsync(next.ActivityId) : AskFinishAsync();
    }
}
