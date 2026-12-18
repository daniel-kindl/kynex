using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>The timed sets of the active workout (R24). The panel holds the logic. This part is what the panel asks of the screen.</summary>
internal sealed partial class ActiveWorkoutViewModel
{
    /// <summary>Gets the timer of the current timed set.</summary>
    public TimedSetPanel Timed { get; }

    /// <summary>Gets a value indicating whether Complete set is the primary action: any set but a timed set, and a timed set while the store saves it.</summary>
    public bool ShowsCompleteSet => IsStrengthSelected && Timed.ShowsComplete;

    /// <summary>Gets a value indicating whether the warm-up mark can change. A timed set keeps the mark that it had at Start until it is saved.</summary>
    public bool CanToggleWarmup => !IsWriting && !Timed.IsLocked;

    /// <summary>Gets the current activity in the session, or null.</summary>
    internal SessionActivity? CurrentActivity => Selected is { IsCardio: false } selected ? _session?.Activities.FirstOrDefault(activity => activity.Id == selected.ActivityId) : null;

    /// <summary>Gets the number of the set that the user logs next.</summary>
    internal int NextSetNumber => (Selected?.Sets.Count ?? 0) + 1;

    /// <summary>Gets a value indicating whether a timer may start: the workout runs and the store does not write.</summary>
    internal bool CanStartTimed => IsActive && !HasOpenSet && !IsWriting;

    /// <summary>Gets a value indicating whether the workout is open, active or paused.</summary>
    internal bool IsWorkoutOpen => _session?.State is WorkoutSessionState.Active or WorkoutSessionState.Paused;

    /// <summary>Tells whether the workout has an activity.</summary>
    /// <param name="activityId">The activity.</param>
    /// <returns>True when the activity is in the workout.</returns>
    internal bool HasActivity(Guid activityId)
    {
        return _session?.Activities.Any(activity => activity.Id == activityId) == true;
    }

    /// <summary>Locks the commands that change the workout while the store writes for the timer, or releases them.</summary>
    /// <param name="on">True to lock.</param>
    internal void SetTimedWriting(bool on)
    {
        IsWriting = on;
    }

    /// <summary>Shows the saving state of a timed set, as Complete set does.</summary>
    /// <param name="setNumber">The number of the set.</param>
    internal void OnTimedSaveStarted(int setNumber)
    {
        _savingNumber = setNumber;
        IsWriting = true;
        IsSaving = true;
    }

    /// <summary>Shows the outcome of the save of a timed set and reads the workout again.</summary>
    /// <param name="outcome">The outcome.</param>
    /// <returns>A task that completes when the workout shows the set.</returns>
    internal async Task OnTimedSaveFinishedAsync(SessionCommandOutcome outcome)
    {
        bool saved = outcome == SessionCommandOutcome.Applied;
        try
        {
            Status = saved ? null : StatusFor(outcome);
            if (saved)
            {
                IsWarmup = false;
            }

            await ReloadAsync(prefill: saved).ConfigureAwait(true);
        }
        finally
        {
            IsSaving = false;
            IsWriting = false;
        }
    }

    /// <summary>Shows an input problem at the inputs.</summary>
    /// <param name="text">The text.</param>
    internal void RejectTimedInput(string text)
    {
        RejectInput(text);
    }

    /// <summary>Shows a status, or clears it when the text is null.</summary>
    /// <param name="text">The text, or null.</param>
    internal void SetStatus(string? text)
    {
        Status = text;
    }

    /// <summary>Locks the inputs while a timer runs and refreshes the commands that it blocks.</summary>
    internal void OnTimerChanged()
    {
        Entry.IsLocked = IsWriting || Timed.IsBusy;
        OnPropertyChanged(nameof(ShowsCompleteSet));
        CompleteSetCommand.RaiseCanExecuteChanged();
        NextStepCommand.RaiseCanExecuteChanged();
        OpenPickerCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(CanToggleWarmup));
        foreach (ActivityItem activity in Activities)
        {
            activity.SelectCommand.RaiseCanExecuteChanged();
        }

        // A removed set would renumber the set that the timer runs, so a set cannot be removed while it runs.
        foreach (SetItem item in Selected?.Sets ?? [])
        {
            item.RemoveCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>Takes the saving state from the runner, which is the source of truth, after the screen showed again. The save may have ended while another screen covered this one.</summary>
    internal void ReconcileTimedSaving()
    {
        if (Timed.IsSaving && !IsSaving)
        {
            OnTimedSaveStarted(Timed.SetNumber);
        }
        else if (!Timed.IsSaving && IsSaving)
        {
            IsSaving = false;
            IsWriting = false;
        }
    }
}
