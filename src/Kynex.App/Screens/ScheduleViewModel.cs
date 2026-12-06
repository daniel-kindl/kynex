using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Schedule;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The weekly schedule (UC-08): the user plans routines on weekdays, moves, skips and removes a plan, sets the time of a
/// reminder and turns the reminders on or off. No change here touches a routine or a workout. Each change goes through the
/// schedule commands, so the reminder check plans the next reminder again.
/// </summary>
internal sealed class ScheduleViewModel : Screen
{
    private const int DAYS_IN_WEEK = 7;

    /// <summary>Initializes a new instance of the <see cref="ScheduleViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public ScheduleViewModel(ScreenContext context)
        : base(context)
    {
        Sheet = new ScheduleSheet(context, OnOverlayChanged);
        Days = [.. WeekDays().Select(CreateDay)];
        ToggleRemindersCommand = new AsyncCommand(ToggleRemindersAsync);
        BackCommand = CreateBackCommand();
    }

    /// <summary>Gets the seven weekdays, from the first day of the week of the locale.</summary>
    public ObservableCollection<ScheduleDay> Days { get; }

    /// <summary>Gets the sheet over the schedule.</summary>
    public ScheduleSheet Sheet { get; }

    /// <summary>Gets a value indicating whether the user turned the reminders on.</summary>
    public bool RemindersOn
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(RemindersStateText));
                OnPropertyChanged(nameof(RemindersToggleLabel));
            }
        }
    }

    /// <summary>Gets the text that says whether the reminders are on.</summary>
    public string RemindersStateText => Context.Formatter.Format(RemindersOn ? TextKey.REMINDERS_ON : TextKey.REMINDERS_OFF);

    /// <summary>Gets the label of the button that turns the reminders on or off.</summary>
    public string RemindersToggleLabel => Context.Formatter.Format(RemindersOn ? TextKey.REMINDERS_TURN_OFF : TextKey.REMINDERS_TURN_ON);

    /// <summary>Gets a value indicating whether the reminders are on and Android does not let Kynex show a notification.</summary>
    public bool NotificationsBlocked => RemindersOn && !Context.Services.ReminderAccess.NotificationsAllowed;

    /// <summary>Gets the text that tells the user how to allow the notifications.</summary>
    public string RemindersBlockedText => Context.Formatter.Format(TextKey.REMINDERS_BLOCKED);

    /// <summary>Gets a value indicating whether the reminders are on and the platform did not set the alarm for the next reminder.</summary>
    public bool AlarmRejected => RemindersOn && Context.Services.Reminders.LastScheduled == ReminderScheduleOutcome.Rejected;

    /// <summary>Gets the text that tells the user that the alarm was not set and that Kynex tries again.</summary>
    public string AlarmRejectedText => Context.Formatter.Format(TextKey.REMINDERS_ALARM_REJECTED);

    /// <summary>Gets the question that waits for an answer, or null.</summary>
    public Confirmation? Confirmation
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasConfirmation));
                OnOverlayChanged();
            }
        }
    }

    /// <summary>Gets a value indicating whether a question shows.</summary>
    public bool HasConfirmation => Confirmation is not null;

    /// <summary>Gets a value indicating whether the schedule shows: no sheet and no question covers it.</summary>
    public bool ShowsSchedule => !HasOverlay;

    /// <inheritdoc/>
    public override bool HasOverlay => Confirmation is not null || Sheet.IsOpen;

    /// <summary>Gets the command that turns the reminders on or off.</summary>
    public AsyncCommand ToggleRemindersCommand { get; }

    /// <summary>Gets the command that goes back.</summary>
    public AsyncCommand BackCommand { get; }

    /// <inheritdoc/>
    public override Task ActivateAsync()
    {
        return ReloadAsync();
    }

    /// <inheritdoc/>
    public override bool TryCloseOverlay()
    {
        if (Confirmation is not null)
        {
            Confirmation = null;
            return true;
        }

        return Sheet.Close();
    }

    private static string StateText(ScreenContext context, PlannedRoutine routine)
    {
        string date = context.Formatter.Date(routine.NextDate);
        return (routine.IsDone, routine.IsSkipped) switch
        {
            (true, _) => context.Formatter.Format(TextKey.SCHEDULE_DONE, date),
            (_, true) => context.Formatter.Format(TextKey.SCHEDULE_SKIPPED, date),
            _ => context.Formatter.Format(TextKey.SCHEDULE_NEXT, date),
        };
    }

    private IEnumerable<DayOfWeek> WeekDays()
    {
        DayOfWeek first = Context.Formatter.FirstDayOfWeek;
        return Enumerable.Range(0, DAYS_IN_WEEK).Select(offset => (DayOfWeek)(((int)first + offset) % DAYS_IN_WEEK));
    }

    private ScheduleDay CreateDay(DayOfWeek day)
    {
        string name = Context.Formatter.DayName(day);
        return new ScheduleDay(day, name, Format(TextKey.SCHEDULE_ADD_NAME, name), new AsyncCommand(() => ChooseRoutineAsync(day)));
    }

    private string Format(string key, params object[] values)
    {
        return Context.Formatter.Format(key, values);
    }

    private void OnOverlayChanged()
    {
        OnPropertyChanged(nameof(HasOverlay));
        OnPropertyChanged(nameof(ShowsSchedule));
    }

    /// <summary>Reads the schedule and shows it. A failed read shows a status and keeps what shows.</summary>
    /// <returns>A task that completes when the screen shows the schedule.</returns>
    private async Task ReloadAsync()
    {
        try
        {
            await Context.Services.Reminders.WhenIdleAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            ScheduleOverview overview = await Context.Services.Schedule.ReadAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            foreach (ScheduleDay day in Days)
            {
                day.Replace(overview.Planned.Where(planned => planned.Day == day.Day).Select(ToItem));
            }

            RemindersOn = overview.RemindersEnabled;
            OnPropertyChanged(nameof(NotificationsBlocked));
            OnPropertyChanged(nameof(AlarmRejected));
        }
        catch (WorkoutStoreException)
        {
            Status = Format(TextKey.STATUS_READ_FAILED);
        }
    }

    private ScheduleItem ToItem(PlannedRoutine routine)
    {
        string date = Context.Formatter.Date(routine.NextDate);
        return new ScheduleItem(
            routine.AssignmentId,
            routine.RoutineName,
            routine.ReminderTime is { } time
                ? Format(TextKey.SCHEDULE_REMINDER_AT, Context.Formatter.TimeOfDay(time))
                : Format(TextKey.SCHEDULE_NO_REMINDER),
            StateText(Context, routine),
            routine.IsSkipped,
            Format(routine.IsSkipped ? TextKey.SCHEDULE_UNSKIP : TextKey.SCHEDULE_SKIP),
            Format(TextKey.SCHEDULE_MOVE_NAME, routine.RoutineName),
            Format(TextKey.SCHEDULE_TIME_NAME, routine.RoutineName),
            Format(routine.IsSkipped ? TextKey.SCHEDULE_UNSKIP_NAME : TextKey.SCHEDULE_SKIP_NAME, routine.RoutineName, date),
            Format(TextKey.SCHEDULE_REMOVE_NAME, routine.RoutineName, Context.Formatter.DayName(routine.Day)),
            new AsyncCommand(() => ChooseDayAsync(routine)),
            new AsyncCommand(() => ChooseTimeAsync(routine)),
            new AsyncCommand(() => SkipAsync(routine), () => !routine.IsDone || routine.IsSkipped),
            new AsyncCommand(() => AskRemoveAsync(routine)));
    }

    /// <summary>Reads the routines and opens the sheet that lets the user choose one for a weekday.</summary>
    /// <param name="day">The weekday.</param>
    /// <returns>A task that completes when the sheet shows.</returns>
    private async Task ChooseRoutineAsync(DayOfWeek day)
    {
        try
        {
            IReadOnlyList<Routine> routines = await Context.Services.Routines.ListAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            Sheet.ShowChoices(
                Format(TextKey.SCHEDULE_CHOOSE_ROUTINE, Context.Formatter.DayName(day)),
                routines.Select(routine => new ScheduleChoice(
                    routine.Name,
                    new AsyncCommand(() => ChangeAsync(() => Context.Services.Schedule.AssignAsync(Guid.NewGuid(), routine.Id, day, ScreenContext.NoCancel))))));
        }
        catch (WorkoutStoreException)
        {
            Status = Format(TextKey.STATUS_READ_FAILED);
        }
    }

    private Task ChooseDayAsync(PlannedRoutine routine)
    {
        Sheet.ShowChoices(
            Format(TextKey.SCHEDULE_CHOOSE_DAY, routine.RoutineName),
            Days
                .Where(day => day.Day != routine.Day)
                .Select(day => new ScheduleChoice(
                    day.Name,
                    new AsyncCommand(() => ChangeAsync(() => Context.Services.Schedule.MoveAsync(routine.AssignmentId, day.Day, ScreenContext.NoCancel))))));
        return Task.CompletedTask;
    }

    private Task ChooseTimeAsync(PlannedRoutine routine)
    {
        Sheet.ShowTime(
            Format(TextKey.SCHEDULE_SET_TIME, routine.RoutineName),
            routine.ReminderTime,
            time => ChangeAsync(() => Context.Services.Schedule.SetReminderTimeAsync(routine.AssignmentId, time, ScreenContext.NoCancel)));
        return Task.CompletedTask;
    }

    private Task SkipAsync(PlannedRoutine routine)
    {
        return ChangeAsync(() => routine.IsSkipped
            ? Context.Services.Schedule.UnskipAsync(routine.AssignmentId, routine.NextDate, ScreenContext.NoCancel)
            : Context.Services.Schedule.SkipAsync(routine.AssignmentId, routine.NextDate, ScreenContext.NoCancel));
    }

    private Task AskRemoveAsync(PlannedRoutine routine)
    {
        Confirmation = new Confirmation(
            Format(TextKey.SCHEDULE_REMOVE_TITLE, routine.RoutineName),
            Format(TextKey.SCHEDULE_REMOVE_MESSAGE),
            Format(TextKey.SCHEDULE_CONFIRM_REMOVE),
            Format(TextKey.CANCEL),
            IsDestructive: true,
            new AsyncCommand(() => ChangeAsync(() => Context.Services.Schedule.RemoveAsync(routine.AssignmentId, ScreenContext.NoCancel))),
            new AsyncCommand(() =>
            {
                Confirmation = null;
                return Task.CompletedTask;
            }));
        return Task.CompletedTask;
    }

    /// <summary>
    /// Turns the reminders on or off. When the user turns them on and Android does not let Kynex show a notification, the
    /// screen asks for the permission. The reminders stay on after a refusal, and the screen says that they cannot show.
    /// </summary>
    /// <returns>A task that completes when the screen shows the new state.</returns>
    private async Task ToggleRemindersAsync()
    {
        bool enable = !RemindersOn;
        ScheduleCommandOutcome outcome = await Context.Services.Schedule.SetRemindersEnabledAsync(enable, ScreenContext.NoCancel).ConfigureAwait(true);
        if (outcome == ScheduleCommandOutcome.Applied && enable && !Context.Services.ReminderAccess.NotificationsAllowed)
        {
            await Context.Services.ReminderAccess.RequestAsync().ConfigureAwait(true);
        }

        await ShowOutcomeAsync(outcome).ConfigureAwait(true);
    }

    /// <summary>Closes the sheet and the question, runs a schedule command, and shows the result.</summary>
    /// <param name="command">The schedule command.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    private async Task ChangeAsync(Func<Task<ScheduleCommandOutcome>> command)
    {
        _ = Sheet.Close();
        Confirmation = null;
        await ShowOutcomeAsync(await command().ConfigureAwait(true)).ConfigureAwait(true);
    }

    private Task ShowOutcomeAsync(ScheduleCommandOutcome outcome)
    {
        Status = outcome switch
        {
            ScheduleCommandOutcome.Applied => null,
            ScheduleCommandOutcome.DuplicateAssignment => Format(TextKey.SCHEDULE_DUPLICATE),
            ScheduleCommandOutcome.UnknownAssignment
                or ScheduleCommandOutcome.DuplicateIdentifier
                or ScheduleCommandOutcome.WrongWeekday
                or ScheduleCommandOutcome.InvalidTime
                or ScheduleCommandOutcome.UnknownRoutine
                or ScheduleCommandOutcome.StoreFailed => Format(TextKey.STATUS_SAVE_FAILED),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, message: null),
        };
        return ReloadAsync();
    }
}
