using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// History: the finished workouts by the local date of their start, the newest date first. In a date, the
/// newest workout is first. A workout shows in the UTC offset of its start, so a later time zone change does not move it.
/// The same workouts show as a list or in a calendar.
/// </summary>
internal sealed class HistoryViewModel : Screen
{
    private const int LIST = 0;
    private const int CALENDAR = 1;

    private readonly HistoryCalendar _calendar;
    private (long Revision, TimeZoneInfo Zone, DateOnly Today)? _shown;
    private MuscleSetsLink? _openedLink;
    private Dictionary<DateOnly, IReadOnlyList<HistoryItem>>? _newDays;

    /// <summary>Initializes a new instance of the <see cref="HistoryViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HistoryViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = CreateStartFreeCommand();
        _calendar = new HistoryCalendar(context);
        Views =
        [
            new ViewChoice(context.Formatter.Format(TextKey.HISTORY_LIST), () => ShowViewAsync(LIST)),
            new ViewChoice(context.Formatter.Format(TextKey.HISTORY_CALENDAR), () => ShowViewAsync(CALENDAR)),
        ];
        Views[LIST].Update(isSelected: true);
        MuscleSets = new MuscleSetsLink(() =>
        {
            LastOpened = null;
            _openedLink = MuscleSets;
            return Context.Navigator.ShowMuscleSetsAsync();
        });
    }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>
    /// Gets the rows of the list in the order that they show: for each date its <see cref="HistoryHeading"/> and its
    /// <see cref="HistoryItem"/> rows. The list builds only the rows on the screen, so a long history opens fast.
    /// </summary>
    public IReadOnlyList<object> Rows
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

    /// <summary>Gets the list and the calendar. One is selected.</summary>
    public IReadOnlyList<ViewChoice> Views { get; }

    /// <summary>Gets the calendar, or null while the list shows.</summary>
    public HistoryCalendar? Calendar
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets a value indicating whether no workout is finished.</summary>
    public bool IsEmpty
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets a value indicating whether a workout is finished.</summary>
    public bool HasWorkouts
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the button that opens the sets per muscle.</summary>
    public MuscleSetsLink MuscleSets { get; }

    /// <summary>Gets the session of the row that opened the detail, so that focus can return to it.</summary>
    public Guid? LastOpened { get; private set; }

    /// <inheritdoc/>
    public override object? FocusTarget => LastOpened is { } sessionId
        ? Rows.OfType<HistoryItem>().FirstOrDefault(item => item.SessionId == sessionId)
        : _openedLink;

    /// <summary>Gets the command that starts a free workout, the next action of the empty state.</summary>
    public AsyncCommand StartFreeCommand { get; }

    /// <inheritdoc/>
    /// <remarks>
    /// Back from the detail shows this same screen again. When no workout changed, and the zone of the device and the day are
    /// the same since the last read, the rows stay, so the list does not read and build every workout again.
    /// </remarks>
    public override async Task ActivateAsync()
    {
        long revision = Context.Services.Sessions.Revision;
        TimeZoneInfo zone = Context.TimeZone;
        DateOnly today = SessionText.Today(Context);
        if (_shown is { } shown && shown.Revision == revision && shown.Zone.Equals(zone) && shown.Today == today)
        {
            return;
        }

        try
        {
            IReadOnlyList<WorkoutSummary> summaries = await Context.Services.Sessions.ListSummariesAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            List<object> rows = [];
            Dictionary<DateOnly, IReadOnlyList<HistoryItem>> days = [];
            foreach (WorkoutDay day in WorkoutCalendar.Group(summaries, zone))
            {
                rows.Add(new HistoryHeading(day.Date, rows.Count == 0, Context.Formatter));
                days[day.Date] = [.. day.Workouts.Select(workout => ToItem(workout, zone))];
                rows.AddRange(days[day.Date]);
            }

            Rows = rows;
            IsEmpty = rows.Count == 0;
            HasWorkouts = rows.Count > 0;
            _newDays = days;
            SetView(IsEmpty || Calendar is null ? LIST : CALENDAR);

            _shown = (revision, zone, today);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
    }

    private Task ShowViewAsync(int view)
    {
        SetView(view);
        return Task.CompletedTask;
    }

    /// <summary>Selects the list or the calendar. The calendar takes new workouts only when it shows, so the list opens without the work of a month.</summary>
    /// <param name="view">The view.</param>
    private void SetView(int view)
    {
        if (view == CALENDAR && _newDays is { } days)
        {
            _calendar.Update(days);
            _newDays = null;
        }

        Calendar = view == CALENDAR ? _calendar : null;
        Views[LIST].Update(view == LIST);
        Views[CALENDAR].Update(view == CALENDAR);
    }

    private HistoryItem ToItem(WorkoutSummary workout, TimeZoneInfo zone)
    {
        return new HistoryItem(workout, Context, zone, sessionId =>
        {
            LastOpened = sessionId;
            return Context.Navigator.ShowDetailAsync(sessionId);
        });
    }
}
