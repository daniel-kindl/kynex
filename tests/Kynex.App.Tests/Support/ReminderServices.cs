using Kynex.Core.Schedule;

namespace Kynex.App.Tests.Support;

/// <summary>The schedule commands and the reminder check that the app services use.</summary>
/// <param name="Schedule">The schedule commands.</param>
/// <param name="Coordinator">The reminder check.</param>
internal sealed record ReminderServices(ScheduleCommands Schedule, ReminderCoordinator Coordinator);
