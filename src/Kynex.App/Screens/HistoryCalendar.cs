using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.Core.Progress;

namespace Kynex.App.Screens;

/// <summary>
/// The calendar of History: one month, with a mark on each day that has a workout, and the workouts of the selected day.
/// It goes from the month of the first workout to the month of today. A week starts on Monday.
/// </summary>
internal sealed class HistoryCalendar : ObservableObject
{
    private const int DAYS_IN_WEEK = 7;

    private readonly ScreenContext _context;
    private IReadOnlyDictionary<DateOnly, IReadOnlyList<HistoryItem>> _workouts = new Dictionary<DateOnly, IReadOnlyList<HistoryItem>>();
    private DateOnly? _month;
    private DateOnly _first;
    private DateOnly _last;
    private DateOnly? _selected;

    /// <summary>Initializes a new instance of the <see cref="HistoryCalendar"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public HistoryCalendar(ScreenContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        PreviousCommand = new AsyncCommand(() => MoveAsync(-1), () => _month > _first);
        NextCommand = new AsyncCommand(() => MoveAsync(1), () => _month < _last);

        // 1 January 2024 is a Monday.
        DateOnly monday = new(2024, 1, 1);
        Weekdays = [.. Enumerable.Range(0, DAYS_IN_WEEK).Select(day => context.Formatter.Weekday(monday.AddDays(day)))];
    }

    /// <summary>Gets the shortest name of each weekday, from Monday.</summary>
    public IReadOnlyList<string> Weekdays { get; }

    /// <summary>Gets the command that shows the month before.</summary>
    public AsyncCommand PreviousCommand { get; }

    /// <summary>Gets the command that shows the month after.</summary>
    public AsyncCommand NextCommand { get; }

    /// <summary>Gets the month and the year.</summary>
    public string MonthText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the column of the first day of the month: 0 for Monday, 6 for Sunday.</summary>
    public int FirstColumn
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets each day of the month.</summary>
    public IReadOnlyList<CalendarDay> Days
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

    /// <summary>Gets a value indicating whether a day is selected. A month without a workout has no selected day.</summary>
    public bool HasSelection
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the date of the selected day, as text.</summary>
    public string SelectedDate
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the workouts of the selected day, the newest first.</summary>
    public IReadOnlyList<HistoryItem> Workouts
    {
        get;
        private set => SetProperty(ref field, value);
    } = [];

    /// <summary>Takes the workouts of History. The month and the selected day stay when they still exist.</summary>
    /// <param name="workouts">The workouts of each local date.</param>
    public void Update(IReadOnlyDictionary<DateOnly, IReadOnlyList<HistoryItem>> workouts)
    {
        ArgumentNullException.ThrowIfNull(workouts);
        _workouts = workouts;

        // A workout can start after today when the clock of the device went back. Its month stays in reach.
        DateOnly today = MonthOf(SessionText.Today(_context));
        DateOnly[] months = [today, .. workouts.Keys.Select(MonthOf)];
        _first = months.Min();
        _last = months.Max();
        Show(DateOnly.FromDayNumber(Math.Clamp((_month ?? today).DayNumber, _first.DayNumber, _last.DayNumber)));
    }

    private static DateOnly MonthOf(DateOnly date)
    {
        return new DateOnly(date.Year, date.Month, 1);
    }

    private Task MoveAsync(int months)
    {
        Show(_month.GetValueOrDefault().AddMonths(months));
        return Task.CompletedTask;
    }

    private void Show(DateOnly month)
    {
        _month = month;
        DateOnly today = SessionText.Today(_context);
        MonthText = _context.Formatter.Month(month);
        FirstColumn = month.DayNumber - MuscleWeek.MondayOf(month).DayNumber;
        Days =
        [
            .. Enumerable.Range(0, DateTime.DaysInMonth(month.Year, month.Month))
                .Select(month.AddDays)
                .Select(date => new CalendarDay(date, _workouts.GetValueOrDefault(date, []), today, _context, SelectAsync)),
        ];
        ShowDay(Days.FirstOrDefault(day => day.HasWorkouts && day.Date == _selected) ?? Days.LastOrDefault(static day => day.HasWorkouts));
        PreviousCommand.RaiseCanExecuteChanged();
        NextCommand.RaiseCanExecuteChanged();
    }

    private Task SelectAsync(CalendarDay day)
    {
        ShowDay(day);
        return Task.CompletedTask;
    }

    private void ShowDay(CalendarDay? selected)
    {
        foreach (CalendarDay day in Days)
        {
            day.Update(ReferenceEquals(day, selected));
        }

        _selected = selected?.Date;
        HasSelection = selected is not null;
        SelectedDate = selected is null ? string.Empty : _context.Formatter.LongDate(selected.Date);
        Workouts = selected?.Workouts ?? [];
    }
}
