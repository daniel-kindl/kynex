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
/// </summary>
internal sealed class HistoryViewModel : Screen
{
    private (long Revision, TimeZoneInfo Zone)? _shown;
    private MuscleSetsLink? _openedLink;

    /// <summary>Initializes a new instance of the <see cref="HistoryViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HistoryViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = CreateStartFreeCommand();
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
    /// Back from the detail shows this same screen again. When no workout changed and the zone of the device is the same
    /// since the last read, the rows stay, so the list does not read and build every workout again.
    /// </remarks>
    public override async Task ActivateAsync()
    {
        long revision = Context.Services.Sessions.Revision;
        TimeZoneInfo zone = Context.TimeZone;
        if (_shown is { } shown && shown.Revision == revision && shown.Zone.Equals(zone))
        {
            return;
        }

        try
        {
            IReadOnlyList<WorkoutSummary> summaries = await Context.Services.Sessions.ListSummariesAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            List<object> rows = [];
            foreach (WorkoutDay day in WorkoutCalendar.Group(summaries, zone))
            {
                rows.Add(new HistoryHeading(day.Date, rows.Count == 0, Context.Formatter));
                rows.AddRange(day.Workouts.Select(workout => ToItem(workout, zone)));
            }

            Rows = rows;
            IsEmpty = rows.Count == 0;
            HasWorkouts = rows.Count > 0;
            _shown = (revision, zone);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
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
