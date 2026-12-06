using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.Schedule;

/// <summary>
/// The commands that read and change the weekly schedule (UC-08). A command reports
/// <see cref="ScheduleCommandOutcome.Applied"/> only after the store committed the change. No schedule command changes
/// a routine or a workout session.
/// </summary>
public sealed class ScheduleCommands
{
    private const string ASSIGN = "assign-routine";
    private const string MOVE = "move-assignment";
    private const string REMOVE = "remove-assignment";
    private const string SET_TIME = "set-reminder-time";
    private const string SKIP = "skip-occurrence";
    private const string UNSKIP = "unskip-occurrence";
    private const string SET_REMINDERS = "set-reminders";
    private const string READ = "read-schedule";

    /// <summary>The completed workouts of the last two days decide whether today's occurrence is done, in any time zone.</summary>
    private static readonly TimeSpan s_lookback = TimeSpan.FromDays(2);

    private readonly IWorkoutSessionRepository _repository;
    private readonly TimeProvider _wallClock;

    /// <summary>Creates the commands.</summary>
    /// <param name="repository">The store.</param>
    /// <param name="wallClock">
    /// The wall clock and the local time zone of the device. It is not the process clock of the workouts, which ignores a
    /// change of the device clock.
    /// </param>
    public ScheduleCommands(IWorkoutSessionRepository repository, TimeProvider wallClock)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(wallClock);
        _repository = repository;
        _wallClock = wallClock;
    }

    /// <summary>
    /// Occurs after the store committed a change of the schedule, on the thread of the command. The reminder check uses
    /// it to plan the next reminder again. A handler must not throw and must not wait for a command.
    /// </summary>
    public event EventHandler<ScheduleChangedEventArgs>? Changed;

    /// <summary>Plans a routine on a weekday. The assignment has no reminder time.</summary>
    /// <param name="assignmentId">The stable identifier of the new assignment.</param>
    /// <param name="routineId">The routine.</param>
    /// <param name="day">The weekday.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The weekday is not a defined value.</exception>
    public Task<ScheduleCommandOutcome> AssignAsync(Guid assignmentId, Guid routineId, DayOfWeek day, CancellationToken cancellationToken)
    {
        WeeklySchedule.RequireDay(day);

        return ChangeAsync(
            ASSIGN,
            (unit, schedule) => unit.FindRoutine(routineId) is null
                ? ScheduleCommandOutcome.UnknownRoutine
                : ToOutcome(schedule.Assign(assignmentId, routineId, day)),
            Arming.None,
            cancellationToken);
    }

    /// <summary>Moves an assignment to another weekday. Its skips go, because their dates no longer have its weekday.</summary>
    /// <param name="assignmentId">The assignment.</param>
    /// <param name="day">The new weekday.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The weekday is not a defined value.</exception>
    public Task<ScheduleCommandOutcome> MoveAsync(Guid assignmentId, DayOfWeek day, CancellationToken cancellationToken)
    {
        WeeklySchedule.RequireDay(day);

        return ChangeAsync(MOVE, (_, schedule) => ToOutcome(schedule.Move(assignmentId, day)), Arming.Of(assignmentId), cancellationToken);
    }

    /// <summary>Removes an assignment and its skips. The routine stays.</summary>
    /// <param name="assignmentId">The assignment.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The outcome.</returns>
    public Task<ScheduleCommandOutcome> RemoveAsync(Guid assignmentId, CancellationToken cancellationToken)
    {
        return ChangeAsync(REMOVE, (_, schedule) => ToOutcome(schedule.Remove(assignmentId)), Arming.None, cancellationToken);
    }

    /// <summary>Sets or clears the local time of the reminder of an assignment.</summary>
    /// <param name="assignmentId">The assignment.</param>
    /// <param name="time">The time of day in whole minutes, or null for no reminder.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The outcome.</returns>
    public Task<ScheduleCommandOutcome> SetReminderTimeAsync(Guid assignmentId, TimeOnly? time, CancellationToken cancellationToken)
    {
        return ChangeAsync(SET_TIME, (_, schedule) => ToOutcome(schedule.SetReminderTime(assignmentId, time)), Arming.Of(assignmentId), cancellationToken);
    }

    /// <summary>Skips the occurrence of an assignment on a date. The assignment, the routine and the workouts stay.</summary>
    /// <param name="assignmentId">The assignment.</param>
    /// <param name="date">The local date of the occurrence.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The outcome.</returns>
    public Task<ScheduleCommandOutcome> SkipAsync(Guid assignmentId, DateOnly date, CancellationToken cancellationToken)
    {
        return ChangeAsync(SKIP, (_, schedule) => ToOutcome(schedule.Skip(assignmentId, date)), Arming.None, cancellationToken);
    }

    /// <summary>Takes back the skip of an occurrence.</summary>
    /// <param name="assignmentId">The assignment.</param>
    /// <param name="date">The local date of the occurrence.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The outcome.</returns>
    public Task<ScheduleCommandOutcome> UnskipAsync(Guid assignmentId, DateOnly date, CancellationToken cancellationToken)
    {
        return ChangeAsync(UNSKIP, (_, schedule) => ToOutcome(schedule.Unskip(assignmentId, date)), Arming.Of(assignmentId), cancellationToken);
    }

    /// <summary>Turns the reminders on or off. The assignments and their times stay.</summary>
    /// <param name="enabled">True to turn the reminders on.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The outcome.</returns>
    public Task<ScheduleCommandOutcome> SetRemindersEnabledAsync(bool enabled, CancellationToken cancellationToken)
    {
        return ChangeAsync(
            SET_REMINDERS,
            (_, schedule) =>
            {
                schedule.SetRemindersEnabled(enabled);
                return ScheduleCommandOutcome.Applied;
            },
            enabled ? Arming.All : Arming.None,
            cancellationToken);
    }

    /// <summary>Reads the schedule as the screens show it, in one read transaction.</summary>
    /// <param name="cancellationToken">Cancels the read before it starts.</param>
    /// <returns>The overview.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<ScheduleOverview> ReadAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = _wallClock.GetUtcNow();
        TimeZoneInfo zone = _wallClock.LocalTimeZone;
        return _repository.ReadAsync(
            READ,
            unit =>
            {
                WeeklySchedule schedule = unit.ReadSchedule();
                return ScheduleOverview.Build(schedule, RoutineNames.Read(unit, schedule), unit.ListCompletedStarts(now - s_lookback), now, zone);
            },
            cancellationToken);
    }

    private static ScheduleCommandOutcome ToOutcome(ScheduleChange change)
    {
        return change switch
        {
            ScheduleChange.Applied => ScheduleCommandOutcome.Applied,
            ScheduleChange.UnknownAssignment => ScheduleCommandOutcome.UnknownAssignment,
            ScheduleChange.DuplicateIdentifier => ScheduleCommandOutcome.DuplicateIdentifier,
            ScheduleChange.DuplicateAssignment => ScheduleCommandOutcome.DuplicateAssignment,
            ScheduleChange.WrongWeekday => ScheduleCommandOutcome.WrongWeekday,
            ScheduleChange.InvalidTime => ScheduleCommandOutcome.InvalidTime,
            _ => throw new ArgumentOutOfRangeException(nameof(change), change, message: null),
        };
    }

    private async Task<ScheduleCommandOutcome> ChangeAsync(
        string operation,
        Func<IWorkoutSessionUnit, WeeklySchedule, ScheduleCommandOutcome> change,
        Arming arming,
        CancellationToken cancellationToken)
    {
        DateTimeOffset changedAt = _wallClock.GetUtcNow();
        ScheduleCommandOutcome outcome;
        try
        {
            outcome = await _repository.UpdateAsync(
                operation,
                unit =>
                {
                    WeeklySchedule schedule = unit.ReadSchedule();
                    ScheduleCommandOutcome result = change(unit, schedule);
                    if (result == ScheduleCommandOutcome.Applied)
                    {
                        unit.SaveSchedule(schedule);
                    }

                    return result;
                },
                cancellationToken).ConfigureAwait(false);
        }
        catch (WorkoutStoreException)
        {
            return ScheduleCommandOutcome.StoreFailed;
        }

        if (outcome == ScheduleCommandOutcome.Applied)
        {
            Changed?.Invoke(this, new ScheduleChangedEventArgs(changedAt, arming.Assignment, arming.AllAssignments));
        }

        return outcome;
    }

    /// <summary>Which reminders a change arms.</summary>
    /// <param name="Assignment">The assignment whose reminder the change arms, or null.</param>
    /// <param name="AllAssignments">True when the change arms the reminders of each assignment.</param>
    private readonly record struct Arming(Guid? Assignment, bool AllAssignments)
    {
        public static Arming None { get; } = new(Assignment: null, AllAssignments: false);

        public static Arming All { get; } = new(Assignment: null, AllAssignments: true);

        public static Arming Of(Guid assignmentId)
        {
            return new Arming(assignmentId, AllAssignments: false);
        }
    }
}
