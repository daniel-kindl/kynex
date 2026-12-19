using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The "Last time" line under the name of the current strength exercise: the working sets of the newest completed
/// workout that has the exercise (R5), in the display unit. It shows the first sets and counts the rest, so it stays
/// short. It is empty when no completed workout has the exercise. The panel reads each activity once.
/// </summary>
/// <param name="context">The screen context.</param>
internal sealed class LastTimePanel(ScreenContext context) : ObservableObject
{
    /// <summary>The number of sets that the line shows.</summary>
    private const int SHOWN_SETS = 3;

    private readonly Dictionary<Guid, IReadOnlyList<SetMeasurement>> _read = [];
    private int _request;

    /// <summary>Gets the text of the line, or an empty text.</summary>
    public string Text
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasText));
            }
        }
    } = string.Empty;

    /// <summary>Gets a value indicating whether the line shows.</summary>
    public bool HasText => Text.Length > 0;

    /// <summary>Shows the line of an activity, or hides it for a cardio activity or no activity.</summary>
    /// <param name="activity">The current activity, or null.</param>
    /// <param name="unit">The weight unit.</param>
    /// <returns>A task that completes when the line shows.</returns>
    public async Task ShowAsync(SessionActivity? activity, WeightUnit unit)
    {
        int request = ++_request;
        if (activity is not { IsCardio: false })
        {
            Text = string.Empty;
            return;
        }

        if (!_read.TryGetValue(activity.Id, out IReadOnlyList<SetMeasurement>? sets))
        {
            try
            {
                sets = (await context.Services.Sessions.FindLastTimeAsync(activity.Exercise, ScreenContext.NoCancel).ConfigureAwait(true))?.Sets ?? [];
            }
            catch (WorkoutStoreException)
            {
                // The line is a hint. A failed read shows no line, and the next selection reads again.
                if (request == _request)
                {
                    Text = string.Empty;
                }

                return;
            }

            _read[activity.Id] = sets;
        }

        // A slower earlier read must not replace the line of a later selection.
        if (request != _request)
        {
            return;
        }

        Text = sets.Count == 0 ? string.Empty : Line(sets, unit);
    }

    private string Line(IReadOnlyList<SetMeasurement> sets, WeightUnit unit)
    {
        string separator = context.Formatter.Format(TextKey.LAST_TIME_SEPARATOR);
        List<string> parts = [.. sets.Take(SHOWN_SETS).Select(set => context.Formatter.SetValues(set, unit))];
        if (sets.Count > SHOWN_SETS)
        {
            parts.Add(context.Formatter.Format(TextKey.LAST_TIME_MORE, context.Formatter.Count(sets.Count - SHOWN_SETS)));
        }

        return context.Formatter.Format(TextKey.LAST_TIME, string.Join(separator, parts));
    }
}
