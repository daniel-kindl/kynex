using System;
using System.Collections.Generic;
using Kynex.Core.Schedule;
using Kynex.Core.Training;

namespace Kynex.Tests;

/// <summary>Collects what the reminders report to the log.</summary>
internal sealed class RecordingReminderListener : IReminderListener
{
    private readonly System.Threading.Lock _gate = new();

    public List<ReminderDecisionKind> Decisions { get; } = [];

    public List<ReminderShowOutcome> Shown { get; } = [];

    public List<(ReminderTrigger Trigger, ReminderScheduleOutcome Outcome)> Scheduled { get; } = [];

    public List<ReminderTrigger> StoreFailures { get; } = [];

    public List<Exception> Faults { get; } = [];

    public void OnDecided(ReminderDecisionKind kind)
    {
        lock (_gate)
        {
            Decisions.Add(kind);
        }
    }

    public void OnShown(ReminderShowOutcome outcome)
    {
        lock (_gate)
        {
            Shown.Add(outcome);
        }
    }

    public void OnScheduled(ReminderTrigger trigger, ReminderScheduleOutcome outcome)
    {
        lock (_gate)
        {
            Scheduled.Add((trigger, outcome));
        }
    }

    public void OnStoreFailed(ReminderTrigger trigger, WorkoutStoreException exception)
    {
        lock (_gate)
        {
            StoreFailures.Add(trigger);
        }
    }

    public void OnFault(Exception exception)
    {
        lock (_gate)
        {
            Faults.Add(exception);
        }
    }
}
