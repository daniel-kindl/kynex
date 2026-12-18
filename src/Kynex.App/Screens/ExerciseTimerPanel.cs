using System;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The timer setting of the exercise that a routine activity uses (R24): whether a timed set counts on past its target. It shows
/// only for an exercise measured in time, and it saves at once, as the rest default of the exercise does.
/// </summary>
/// <param name="context">The screen context.</param>
/// <param name="status">Shows a message, or clears it when the text is null.</param>
internal sealed class ExerciseTimerPanel(ScreenContext context, Action<string?> status) : ObservableObject
{
    private readonly ScreenContext _context = context;
    private readonly Action<string?> _status = status;
    private Guid? _exerciseId;
    private bool _isLoading;

    /// <summary>Gets a value indicating whether the setting shows: the exercise is measured in time and has an id.</summary>
    public bool IsVisible
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets or sets a value indicating whether a timed set of the exercise counts on past its target.</summary>
    public bool CountsOn
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && !_isLoading)
            {
                Detached.Run(SaveAsync(value));
            }
        }
    }

    /// <summary>Shows the setting of an activity.</summary>
    /// <param name="activity">The routine activity, or null.</param>
    /// <returns>A task that completes when the store answered.</returns>
    public async Task ShowAsync(RoutineActivity? activity)
    {
        _exerciseId = activity?.Exercise?.ExerciseId;
        bool timed = _exerciseId is not null && activity?.Form is MeasurementForm.Duration or MeasurementForm.WeightAndDuration;
        IsVisible = timed;
        bool countsOn = false;
        if (timed && _exerciseId is { } id)
        {
            try
            {
                countsOn = await _context.Services.TimedSets.GetOvertimeAsync(id, ScreenContext.NoCancel).ConfigureAwait(true);
            }
            catch (WorkoutStoreException)
            {
                _status(_context.Formatter.Format(TextKey.STATUS_READ_FAILED));
            }
        }

        _isLoading = true;
        CountsOn = countsOn;
        _isLoading = false;
    }

    private async Task SaveAsync(bool countsOn)
    {
        if (_exerciseId is not { } id)
        {
            return;
        }

        try
        {
            _ = await _context.Services.TimedSets.SetOvertimeAsync(id, countsOn, ScreenContext.NoCancel).ConfigureAwait(true);
            _status(null);
        }
        catch (WorkoutStoreException)
        {
            _status(_context.Formatter.Format(TextKey.STATUS_SAVE_FAILED));
            _isLoading = true;
            CountsOn = !countsOn;
            _isLoading = false;
        }
    }
}
