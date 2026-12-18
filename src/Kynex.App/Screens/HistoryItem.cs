using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// A finished workout in the History list. It formats its text the first time the list reads it, so a long history
/// formats only the rows on the screen.
/// </summary>
internal sealed class HistoryItem
{
    private readonly WorkoutSummary _workout;
    private readonly ScreenContext _context;
    private readonly TimeZoneInfo _zone;
    private readonly Func<Guid, Task> _open;

    /// <summary>Initializes a new instance of the <see cref="HistoryItem"/> class.</summary>
    /// <param name="workout">The finished workout.</param>
    /// <param name="context">The screen context, for the text.</param>
    /// <param name="zone">The zone of the device when the list read the workouts, so each row and its date heading agree.</param>
    /// <param name="open">Opens the detail of a session.</param>
    public HistoryItem(WorkoutSummary workout, ScreenContext context, TimeZoneInfo zone, Func<Guid, Task> open)
    {
        ArgumentNullException.ThrowIfNull(workout);
        _workout = workout;
        _context = context;
        _zone = zone;
        _open = open;
        OpenCommand = new AsyncCommand(() => _open(SessionId));
    }

    /// <summary>Gets the session.</summary>
    public Guid SessionId => _workout.Id;

    /// <summary>Gets the local date of the start.</summary>
    public string Date => Text.Date;

    /// <summary>Gets the names of the activities in their order, or a text that says there are none.</summary>
    public string Names => Text.Names;

    /// <summary>Gets the local start and end time, with "next day" when the workout ends on a later date.</summary>
    public string Times => Text.Times;

    /// <summary>Gets the active time.</summary>
    public string Duration => Text.Duration;

    /// <summary>Gets the number of exercises and sets, as text.</summary>
    public string Size => Text.Size;

    /// <summary>Gets the times and the number of sets, as one secondary line of the row.</summary>
    public string Detail => Text.Detail;

    /// <summary>Gets the text that a screen reader reads for the row.</summary>
    public string AccessibleName => Text.AccessibleName;

    /// <summary>Gets the command that opens the detail.</summary>
    public AsyncCommand OpenCommand { get; }

    private RowText Text => field ??= Format();

    private RowText Format()
    {
        string date = SessionText.Date(_context, _workout, _zone);
        string time = SessionText.Times(_context, _workout, _zone);
        string duration = _context.Formatter.Duration(_workout.ActiveDuration);
        string size = SessionText.Size(_context, _workout);
        string names = _workout.Activities.Count == 0
            ? _context.Formatter.Format(TextKey.HISTORY_NO_EXERCISES)
            : string.Join(_context.Formatter.Format(TextKey.NAME_SEPARATOR), _workout.Activities.Select(activity => activity.ExerciseName ?? CardioNames.Of(_context.Formatter, activity.CardioType ?? CardioType.GenericCardio)));
        return new RowText(
            date,
            names,
            time,
            duration,
            size,
            _context.Formatter.Format(TextKey.HISTORY_ROW_DETAIL, time, _workout.SetCount),
            _context.Formatter.Format(TextKey.HISTORY_ROW, date, time, duration, size, names));
    }

    private sealed record RowText(string Date, string Names, string Times, string Duration, string Size, string Detail, string AccessibleName);
}
