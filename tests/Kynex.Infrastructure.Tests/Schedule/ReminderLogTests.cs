using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.Schedule;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.Schedule;

/// <summary>
/// The log of the reminders: the outcome of each alarm request, each decision and each show. A rejected alarm is an
/// error, because no reminder shows until a later check sets an alarm. No event holds a routine name.
/// </summary>
public sealed class ReminderLogTests
{
    private const string MARKER_ROUTINE = "MarkerRoutine4711";

    private readonly CollectingLogger<ReminderLog> _logger = new();

    [Fact]
    public void AnExactAlarmIsAnInformationEventWithTheTriggerAndTheOutcome()
    {
        new ReminderLog(_logger).OnScheduled(ReminderTrigger.Restart, ReminderScheduleOutcome.Exact);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal((LogLevel.Information, 40, "ReminderAlarmSet"), (entry.Level, entry.EventId.Id, entry.EventId.Name));
        Assert.Equal(ReminderTrigger.Restart, Field(entry, "Trigger"));
    }

    [Fact]
    public void AnInexactAlarmIsAWarningBecauseTheReminderCanComeLate()
    {
        new ReminderLog(_logger).OnScheduled(ReminderTrigger.Edited, ReminderScheduleOutcome.Inexact);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal((LogLevel.Warning, 41, "ReminderAlarmInexact"), (entry.Level, entry.EventId.Id, entry.EventId.Name));
        Assert.Equal(ReminderTrigger.Edited, Field(entry, "Trigger"));
    }

    [Fact]
    public void ARejectedAlarmIsAnErrorWithTheTrigger()
    {
        new ReminderLog(_logger).OnScheduled(ReminderTrigger.Launch, ReminderScheduleOutcome.Rejected);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal((LogLevel.Error, 42, "ReminderAlarmRejected"), (entry.Level, entry.EventId.Id, entry.EventId.Name));
        Assert.Equal(ReminderTrigger.Launch, Field(entry, "Trigger"));
    }

    [Fact]
    public void NoNextReminderIsADebugEvent()
    {
        new ReminderLog(_logger).OnScheduled(ReminderTrigger.Alarm, ReminderScheduleOutcome.None);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal((LogLevel.Debug, 43, "ReminderNoneNext"), (entry.Level, entry.EventId.Id, entry.EventId.Name));
    }

    [Fact]
    public void ADecisionIsAnInformationEventWithTheKind()
    {
        new ReminderLog(_logger).OnDecided(ReminderDecisionKind.WorkoutOpen);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal((LogLevel.Information, 44, "ReminderDecided"), (entry.Level, entry.EventId.Id, entry.EventId.Name));
        Assert.Equal(ReminderDecisionKind.WorkoutOpen, Field(entry, "Decision"));
    }

    [Fact]
    public void AReminderThatCameTooLateIsAWarningBecauseTheUserLostIt()
    {
        new ReminderLog(_logger).OnDecided(ReminderDecisionKind.TooLate);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal((LogLevel.Warning, 49, "ReminderDroppedTooLate"), (entry.Level, entry.EventId.Id, entry.EventId.Name));
    }

    [Fact]
    public void AnAlreadyPastDecisionIsAnInformationEventAndNoLoss()
    {
        new ReminderLog(_logger).OnDecided(ReminderDecisionKind.AlreadyPast);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal((LogLevel.Information, 44, "ReminderDecided"), (entry.Level, entry.EventId.Id, entry.EventId.Name));
        Assert.Equal(ReminderDecisionKind.AlreadyPast, Field(entry, "Decision"));
    }

    [Fact]
    public async Task ADroppedReminderOfAMarkerRoutineIsLoggedAndTheLogHoldsNoRoutineName()
    {
        using ReminderHarness harness = new();
        ReminderLog log = new(_logger);
        (ScheduleCommands schedule, ReminderCoordinator reminders) = harness.Process(listener: log);
        _ = await harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0), MARKER_ROUTINE);
        await reminders.WhenIdleAsync(Cancel);
        harness.Clock.Advance(TimeSpan.FromHours(2));

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Empty(harness.Notifier.Shown);
        _ = Assert.Single(_logger.Entries, static entry => entry.Level == LogLevel.Warning && entry.EventId.Id == 49);
        foreach (LogEntry entry in _logger.Entries)
        {
            Assert.DoesNotContain(MARKER_ROUTINE, entry.AllText, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void AShownReminderIsInformationAndABlockedOrFailedShowIsAWarning()
    {
        ReminderLog log = new(_logger);

        log.OnShown(ReminderShowOutcome.Shown);
        log.OnShown(ReminderShowOutcome.Blocked);
        log.OnShown(ReminderShowOutcome.Failed);

        Assert.Equal([LogLevel.Information, LogLevel.Warning, LogLevel.Warning], _logger.Entries.Select(static entry => entry.Level));
        Assert.Equal([45, 46, 46], _logger.Entries.Select(static entry => entry.EventId.Id));
        Assert.Equal(ReminderShowOutcome.Failed, Field(_logger.Entries[2], "Outcome"));
    }

    [Fact]
    public void AStoreFailureIsAWarningWithTheTriggerAndTheException()
    {
        WorkoutStoreException failure = new("check-reminders failed");

        new ReminderLog(_logger).OnStoreFailed(ReminderTrigger.Alarm, failure);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal((LogLevel.Warning, 47, "ReminderStoreFailed"), (entry.Level, entry.EventId.Id, entry.EventId.Name));
        Assert.Same(failure, entry.Exception);
        Assert.Equal(ReminderTrigger.Alarm, Field(entry, "Trigger"));
    }

    [Fact]
    public void AFaultIsAWarningWithTheExceptionTypeAndNotTheMessage()
    {
        InvalidOperationException fault = new($"The notification of {MARKER_ROUTINE} failed.");

        new ReminderLog(_logger).OnFault(fault);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal((LogLevel.Warning, 48, "ReminderFault"), (entry.Level, entry.EventId.Id, entry.EventId.Name));
        Assert.Equal("System.InvalidOperationException", Field(entry, "ExceptionType"));
        Assert.Null(entry.Exception);
        Assert.DoesNotContain(MARKER_ROUTINE, entry.AllText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ACheckWithAMarkerRoutineLogsTheRejectedAlarmAndNoRoutineName()
    {
        using ReminderHarness harness = new();
        ReminderLog log = new(_logger);
        (ScheduleCommands schedule, ReminderCoordinator reminders) = harness.Process(listener: log);
        harness.Scheduler.Outcome = ReminderScheduleOutcome.Rejected;
        _ = await harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0), MARKER_ROUTINE);
        await reminders.WhenIdleAsync(Cancel);

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Equal(MARKER_ROUTINE, Assert.Single(harness.Notifier.Shown).RoutineName);
        Assert.Contains(_logger.Entries, static entry => entry.Level == LogLevel.Error && entry.EventId.Id == 42);
        Assert.Contains(_logger.Entries, static entry => entry.EventId.Id == 44);
        Assert.Contains(_logger.Entries, static entry => entry.EventId.Id == 45);
        foreach (LogEntry entry in _logger.Entries)
        {
            Assert.DoesNotContain(MARKER_ROUTINE, entry.AllText, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static object? Field(LogEntry entry, string name)
    {
        return entry.Fields.Single(field => string.Equals(field.Key, name, StringComparison.Ordinal)).Value;
    }
}
