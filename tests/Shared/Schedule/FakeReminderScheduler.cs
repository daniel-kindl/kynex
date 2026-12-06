using System.Collections.Generic;
using Kynex.Core.Schedule;

namespace Kynex.Tests;

/// <summary>Collects the alarm requests of the reminders. It keeps one alarm at most, as the platform does.</summary>
internal sealed class FakeReminderScheduler : IReminderScheduler
{
    private readonly System.Threading.Lock _gate = new();
    private readonly List<ReminderOccurrence> _requests = [];

    /// <summary>Gets or sets what the next request gives. A test sets it to reject the request.</summary>
    public ReminderScheduleOutcome Outcome { get; set; } = ReminderScheduleOutcome.Exact;

    /// <summary>Gets the occurrence of the alarm that is set now, or null when no alarm is set.</summary>
    public ReminderOccurrence? Alarm { get; private set; }

    /// <summary>Gets each request, in order.</summary>
    public IReadOnlyList<ReminderOccurrence> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    public ReminderScheduleOutcome Schedule(ReminderOccurrence occurrence)
    {
        lock (_gate)
        {
            _requests.Add(occurrence);
            Alarm = Outcome == ReminderScheduleOutcome.Rejected ? null : occurrence;
            return Outcome;
        }
    }

    public void Cancel()
    {
        lock (_gate)
        {
            Alarm = null;
        }
    }
}
