using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The "Last time" lines under the name of the current strength exercise: the date of the newest completed workout that
/// has the exercise, then its working sets (R5), in the display unit. Equal sets in a row are one line, for example
/// "3 sets of 65 kg × 5", in set order. It shows the first groups and counts the other sets, so it stays short. It is empty
/// when no completed workout has the exercise. The panel reads each activity once.
/// </summary>
/// <param name="context">The screen context.</param>
internal sealed class LastTimePanel(ScreenContext context) : ObservableObject
{
    /// <summary>The number of groups that the lines show.</summary>
    private const int SHOWN_GROUPS = 3;

    private readonly Dictionary<Guid, LastTimeSets?> _read = [];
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

        if (!_read.TryGetValue(activity.Id, out LastTimeSets? last))
        {
            try
            {
                last = await context.Services.Sessions.FindLastTimeAsync(activity.Exercise, ScreenContext.NoCancel).ConfigureAwait(true);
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

            _read[activity.Id] = last;
        }

        // A slower earlier read must not replace the line of a later selection.
        if (request != _request)
        {
            return;
        }

        Text = last is not { Sets.Count: > 0 } ? string.Empty : Lines(last, unit);
    }

    private string Lines(LastTimeSets last, WeightUnit unit)
    {
        DateOnly date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(last.StartedUtc, context.TimeZone).DateTime);
        List<string> lines = [context.Formatter.Format(TextKey.LAST_TIME, context.Formatter.ShortDate(date, SessionText.Today(context)))];
        List<(string Values, int Count)> groups = [];
        foreach (string values in last.Sets.Select(set => context.Formatter.SetValues(set, unit)))
        {
            if (groups.Count > 0 && string.Equals(groups[^1].Values, values, StringComparison.Ordinal))
            {
                groups[^1] = (values, groups[^1].Count + 1);
            }
            else
            {
                groups.Add((values, 1));
            }
        }

        lines.AddRange(groups.Take(SHOWN_GROUPS).Select(group => group.Count == 1
            ? context.Formatter.Format(TextKey.LAST_TIME_GROUP_ONE, group.Values)
            : context.Formatter.Format(TextKey.LAST_TIME_GROUP, context.Formatter.Count(group.Count), group.Values)));
        int hidden = groups.Skip(SHOWN_GROUPS).Sum(static group => group.Count);
        if (hidden > 0)
        {
            lines.Add(context.Formatter.Format(TextKey.LAST_TIME_MORE, context.Formatter.Count(hidden)));
        }

        return string.Join('\n', lines);
    }
}
