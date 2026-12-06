using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Schedule;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The routines that the weekly schedule plans for today on Home. A routine that the user skipped, or that the user
/// already trained on this date, does not show. Each routine starts a workout with one tap.
/// </summary>
/// <param name="context">The screen context.</param>
/// <param name="started">Tells Home the status text that the start of a routine gave, or null.</param>
/// <param name="changed">Tells Home that the list changed.</param>
internal sealed class PlannedTodayPanel(ScreenContext context, Action<string?> started, Action changed) : ObservableObject
{
    /// <summary>Gets the routines that are planned for today, in time order.</summary>
    public ObservableCollection<RoutineItem> Items { get; } = [];

    /// <summary>Gets a value indicating whether a routine is planned for today.</summary>
    public bool HasItems => Items.Count > 0;

    /// <summary>Reads the schedule and shows the routines for today.</summary>
    /// <returns>A task that completes when the list shows.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read the schedule.</exception>
    public async Task LoadAsync()
    {
        ScheduleOverview overview = await context.Services.Schedule.ReadAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        Items.Clear();
        foreach (PlannedRoutine planned in overview.Planned.Where(item => item.NextDate == overview.Today && !item.IsSkipped && !item.IsDone))
        {
            Guid routineId = planned.RoutineId;
            Items.Add(new RoutineItem(
                routineId,
                planned.RoutineName,
                planned.ReminderTime is { } time
                    ? context.Formatter.Format(TextKey.SCHEDULE_REMINDER_AT, context.Formatter.TimeOfDay(time))
                    : context.Formatter.Format(TextKey.SCHEDULE_NO_REMINDER),
                new AsyncCommand(async () => started(await HomeViewModel.StartAsync(() => context.Services.Sessions.StartFromRoutineAsync(routineId, ScreenContext.NoCancel), context).ConfigureAwait(true)))));
        }

        OnPropertyChanged(nameof(HasItems));
        changed();
    }
}
