using System.Collections.Generic;
using Kynex.Core.Schedule;

namespace Kynex.Tests;

/// <summary>Collects the reminders that the app shows.</summary>
internal sealed class FakeReminderNotifier : IReminderNotifier
{
    private readonly System.Threading.Lock _gate = new();
    private readonly List<ReminderOccurrence> _shown = [];

    public bool IsBlocked { get; set; }

    /// <summary>Gets or sets what the next show gives. A test sets it to fail the show.</summary>
    public ReminderShowOutcome Outcome { get; set; } = ReminderShowOutcome.Shown;

    /// <summary>Gets each reminder that the app asked to show, in order.</summary>
    public IReadOnlyList<ReminderOccurrence> Shown
    {
        get
        {
            lock (_gate)
            {
                return [.. _shown];
            }
        }
    }

    public ReminderShowOutcome Show(ReminderOccurrence occurrence)
    {
        lock (_gate)
        {
            _shown.Add(occurrence);
            return Outcome;
        }
    }
}
