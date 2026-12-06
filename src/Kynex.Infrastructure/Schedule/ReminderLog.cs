using System;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Microsoft.Extensions.Logging;

namespace Kynex.Infrastructure.Schedule;

/// <summary>
/// Writes the outcomes of the reminder checks to the log: what the platform did with each alarm request, each decision,
/// each show, and each reminder that came too late. No event holds a routine name, an exercise name or a workout value.
/// The event identifiers 40 to 49 are stable, and each identifier has one level.
/// </summary>
/// <param name="logger">The logger.</param>
public sealed partial class ReminderLog(ILogger<ReminderLog> logger) : IReminderListener
{
    private readonly ILogger<ReminderLog> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc/>
    public void OnDecided(ReminderDecisionKind kind)
    {
        if (kind == ReminderDecisionKind.TooLate)
        {
            DroppedTooLate(_logger);
        }
        else
        {
            Decided(_logger, kind);
        }
    }

    /// <inheritdoc/>
    public void OnShown(ReminderShowOutcome outcome)
    {
        if (outcome == ReminderShowOutcome.Shown)
        {
            Shown(_logger);
        }
        else
        {
            NotShown(_logger, outcome);
        }
    }

    /// <inheritdoc/>
    public void OnScheduled(ReminderTrigger trigger, ReminderScheduleOutcome outcome)
    {
        switch (outcome)
        {
            case ReminderScheduleOutcome.Exact:
                AlarmSet(_logger, trigger);
                break;
            case ReminderScheduleOutcome.Inexact:
                AlarmInexact(_logger, trigger);
                break;
            case ReminderScheduleOutcome.Rejected:
                AlarmRejected(_logger, trigger);
                break;
            case ReminderScheduleOutcome.None:
                NoneNext(_logger, trigger);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(outcome), outcome, message: null);
        }
    }

    /// <inheritdoc/>
    public void OnStoreFailed(ReminderTrigger trigger, WorkoutStoreException exception)
    {
        StoreFailed(_logger, trigger, exception);
    }

    /// <inheritdoc/>
    public void OnFault(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        Fault(_logger, exception.GetType().FullName ?? exception.GetType().Name);
    }

    [LoggerMessage(EventId = 40, EventName = "ReminderAlarmSet", Level = LogLevel.Information, Message = "The reminder alarm is set as an exact alarm: trigger={Trigger}")]
    private static partial void AlarmSet(ILogger logger, ReminderTrigger trigger);

    [LoggerMessage(EventId = 41, EventName = "ReminderAlarmInexact", Level = LogLevel.Warning, Message = "The reminder alarm is set as an inexact alarm, because exact alarms are not allowed. A reminder can come late: trigger={Trigger}")]
    private static partial void AlarmInexact(ILogger logger, ReminderTrigger trigger);

    [LoggerMessage(EventId = 42, EventName = "ReminderAlarmRejected", Level = LogLevel.Error, Message = "The platform rejected the reminder alarm. No reminder shows until a later check sets an alarm: trigger={Trigger}")]
    private static partial void AlarmRejected(ILogger logger, ReminderTrigger trigger);

    [LoggerMessage(EventId = 43, EventName = "ReminderNoneNext", Level = LogLevel.Debug, Message = "No reminder is next, so Kynex keeps no alarm: trigger={Trigger}")]
    private static partial void NoneNext(ILogger logger, ReminderTrigger trigger);

    [LoggerMessage(EventId = 44, EventName = "ReminderDecided", Level = LogLevel.Information, Message = "A due reminder is decided: {Decision}")]
    private static partial void Decided(ILogger logger, ReminderDecisionKind decision);

    [LoggerMessage(EventId = 45, EventName = "ReminderShown", Level = LogLevel.Information, Message = "A reminder is shown.")]
    private static partial void Shown(ILogger logger);

    [LoggerMessage(EventId = 46, EventName = "ReminderNotShown", Level = LogLevel.Warning, Message = "A reminder is not shown: {Outcome}")]
    private static partial void NotShown(ILogger logger, ReminderShowOutcome outcome);

    [LoggerMessage(EventId = 47, EventName = "ReminderStoreFailed", Level = LogLevel.Warning, Message = "The store failed during a reminder check. The check shows no reminder and sets no alarm: trigger={Trigger}")]
    private static partial void StoreFailed(ILogger logger, ReminderTrigger trigger, Exception exception);

    [LoggerMessage(EventId = 48, EventName = "ReminderFault", Level = LogLevel.Warning, Message = "The reminder platform adapter had a fault and the checks go on: {ExceptionType}")]
    private static partial void Fault(ILogger logger, string exceptionType);

    [LoggerMessage(EventId = 49, EventName = "ReminderDroppedTooLate", Level = LogLevel.Warning, Message = "A reminder came too late and was dropped, so the user got no alert for it. The alarm was lost or came more than the late tolerance after its time.")]
    private static partial void DroppedTooLate(ILogger logger);
}
