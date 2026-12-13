using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// History: the finished workouts by the local date of their start, the newest date first (R-024). In a date, the
/// newest workout is first. A workout shows in the UTC offset of its start, so a later time zone change does not move it.
/// The sessions of other apps from Health Connect show on their own local date as text with their origin.
/// </summary>
internal sealed class HistoryViewModel : Screen
{
    /// <summary>Initializes a new instance of the <see cref="HistoryViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HistoryViewModel(ScreenContext context)
        : base(context)
    {
        StartFreeCommand = CreateStartFreeCommand();
    }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>
    /// Gets the rows of the list in the order that they show: for each date its <see cref="HistoryHeading"/>, its
    /// <see cref="HistoryItem"/> rows and its <see cref="ImportedHistoryItem"/> rows. The list builds only the rows on the
    /// screen, so a long history opens fast (AC-039).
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

    /// <summary>Gets the session of the row that opened the detail, so that focus can return to it.</summary>
    public Guid? LastOpened { get; private set; }

    /// <inheritdoc/>
    public override object? FocusTarget => LastOpened is { } sessionId ? Rows.OfType<HistoryItem>().FirstOrDefault(item => item.SessionId == sessionId) : null;

    /// <summary>Gets the command that starts a free workout, the next action of the empty state.</summary>
    public AsyncCommand StartFreeCommand { get; }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        try
        {
            IReadOnlyList<WorkoutSummary> summaries = await Context.Services.Sessions.ListSummariesAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            IReadOnlyDictionary<DateOnly, IReadOnlyList<ImportedHistoryItem>> imported = await ImportedHistory.ReadAsync(Context).ConfigureAwait(true);
            Dictionary<DateOnly, IReadOnlyList<HistoryItem>> workouts = WorkoutCalendar.Group(summaries, Context.TimeZone)
                .ToDictionary(static day => day.Date, day => (IReadOnlyList<HistoryItem>)[.. day.Workouts.Select(ToItem)]);
            List<object> rows = [];
            foreach (DateOnly date in workouts.Keys.Union(imported.Keys).OrderDescending())
            {
                rows.Add(new HistoryHeading(Context.Formatter.LongDate(date), rows.Count == 0));
                rows.AddRange(workouts.GetValueOrDefault(date, []));
                rows.AddRange(imported.GetValueOrDefault(date, []));
            }

            Rows = rows;
            IsEmpty = rows.Count == 0;
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
    }

    private HistoryItem ToItem(WorkoutSummary workout)
    {
        Guid sessionId = workout.Id;
        string date = SessionText.Date(Context, workout);
        string time = SessionText.Times(Context, workout);
        string duration = Context.Formatter.Duration(workout.ActiveDuration);
        string size = SessionText.Size(Context, workout);
        string names = workout.Activities.Count == 0
            ? Context.Formatter.Format(TextKey.HISTORY_NO_EXERCISES)
            : string.Join(Context.Formatter.Format(TextKey.NAME_SEPARATOR), workout.Activities.Select(activity => activity.ExerciseName ?? CardioNames.Of(Context.Formatter, activity.CardioType ?? CardioType.GenericCardio)));
        return new HistoryItem(
            sessionId,
            date,
            names,
            time,
            duration,
            size,
            Context.Formatter.Format(TextKey.HISTORY_ROW_DETAIL, time, workout.SetCount),
            Context.Formatter.Format(TextKey.HISTORY_ROW, date, time, duration, size, names),
            new AsyncCommand(() =>
            {
                LastOpened = sessionId;
                return Context.Navigator.ShowDetailAsync(sessionId);
            }));
    }
}
