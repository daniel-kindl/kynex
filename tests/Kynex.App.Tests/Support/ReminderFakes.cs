using Kynex.Core.Schedule;
using Kynex.Core.Training;

namespace Kynex.App.Tests.Support;

/// <summary>The fake platform of the reminders: the permission, the alarm and the notification. The tests read what they got.</summary>
internal sealed class ReminderFakes
{
    public FakeReminderAccess Access { get; } = new();

    public FakeReminderScheduler Scheduler { get; } = new();

    public FakeReminderNotifier Notifier { get; } = new();

    /// <summary>Builds the schedule commands and the reminder check on a store, with the fake platform.</summary>
    /// <param name="store">The store.</param>
    /// <param name="clock">The wall clock.</param>
    /// <returns>The commands and the check.</returns>
    public ReminderServices Create(IWorkoutSessionRepository store, System.TimeProvider clock)
    {
        ScheduleCommands schedule = new(store, clock);
        return new ReminderServices(schedule, new ReminderCoordinator(store, schedule, clock, Scheduler, Notifier, new RecordingReminderListener()));
    }
}
