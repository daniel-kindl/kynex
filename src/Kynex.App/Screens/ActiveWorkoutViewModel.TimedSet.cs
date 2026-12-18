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

    /// <summary>Gets the current activity in the session, or null.</summary>
    internal SessionActivity? CurrentActivity => Selected is { IsCardio: false } selected ? _session?.Activities.FirstOrDefault(activity => activity.Id == selected.ActivityId) : null;

    /// <summary>Gets the number of the set that the user logs next.</summary>
    internal int NextSetNumber => (Selected?.Sets.Count ?? 0) + 1;

    /// <summary>Gets a value indicating whether a timer may start: the workout runs and the store does not write.</summary>
    internal bool CanStartTimed => IsActive && !HasOpenSet && !IsWriting;

    /// <summary>Saves a set that a timer measured, as Complete set does.</summary>
    /// <param name="activityId">The activity.</param>
    /// <param name="measurement">The values.</param>
    /// <returns>True when the store saved the set.</returns>
    internal async Task<bool> RecordTimedAsync(Guid activityId, SetMeasurement measurement)
    {
        return Selected is { IsCardio: false } selected && selected.ActivityId == activityId && await RecordSetAsync(selected, measurement).ConfigureAwait(true);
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
        foreach (ActivityItem activity in Activities)
        {
            activity.SelectCommand.RaiseCanExecuteChanged();
        }
    }
}
