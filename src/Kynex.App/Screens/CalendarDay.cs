using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;

namespace Kynex.App.Screens;

/// <summary>A day in the calendar of History. Only a day with a workout can be selected.</summary>
internal sealed class CalendarDay : ObservableObject
{
    /// <summary>Initializes a new instance of the <see cref="CalendarDay"/> class.</summary>
    /// <param name="date">The local date.</param>
    /// <param name="workouts">The workouts that started on the date.</param>
    /// <param name="today">The local date of today.</param>
    /// <param name="context">The screen context, for the text.</param>
    /// <param name="select">Selects the day.</param>
    public CalendarDay(DateOnly date, IReadOnlyList<HistoryItem> workouts, DateOnly today, ScreenContext context, Func<CalendarDay, Task> select)
    {
        ArgumentNullException.ThrowIfNull(workouts);
        ArgumentNullException.ThrowIfNull(context);
        Date = date;
        Workouts = workouts;
        IsFuture = date > today;
        Number = context.Formatter.Count(date.Day);
        AccessibleName = context.Formatter.Format(
            workouts.Count == 1 ? TextKey.HISTORY_DAY_ONE : TextKey.HISTORY_DAY,
            context.Formatter.LongDate(date),
            context.Formatter.Count(workouts.Count));
        SelectCommand = new AsyncCommand(() => select(this));
    }

    /// <summary>Gets the local date.</summary>
    public DateOnly Date { get; }

    /// <summary>Gets the day of the month, as text.</summary>
    public string Number { get; }

    /// <summary>Gets the workouts of the day, the newest first.</summary>
    public IReadOnlyList<HistoryItem> Workouts { get; }

    /// <summary>Gets a value indicating whether the day has a workout.</summary>
    public bool HasWorkouts => Workouts.Count > 0;

    /// <summary>Gets a value indicating whether the day is after today.</summary>
    public bool IsFuture { get; }

    /// <summary>Gets a value indicating whether the calendar shows the workouts of the day.</summary>
    public bool IsSelected { get; private set; }

    /// <summary>Gets the date and the number of workouts, for a screen reader.</summary>
    public string AccessibleName { get; }

    /// <summary>Gets the command that selects the day.</summary>
    public AsyncCommand SelectCommand { get; }

    /// <summary>Tells the day whether it is selected.</summary>
    /// <param name="isSelected">True when the calendar shows the workouts of the day.</param>
    public void Update(bool isSelected)
    {
        IsSelected = isSelected;

        // A tap on the selected day toggles its button on screen, so the property says its state again, also when it is the same.
        OnPropertyChanged(nameof(IsSelected));
    }
}
