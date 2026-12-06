using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Training;

namespace Kynex.Core.HeartRate;

/// <summary>
/// The analytic inclusion window of a workout (AC-012): the heart rate samples whose receipt time is inside an active
/// period, from its start up to but not at its end. A paused interval is outside. A correction of the workout time
/// moves the window. It never changes a ledger entry (invariant 3).
/// </summary>
public static class HeartRateWindow
{
    /// <summary>Selects the samples of a ledger inside the active periods of a workout, in ledger order.</summary>
    /// <param name="session">The workout.</param>
    /// <param name="ledger">The heart rate ledger of the workout.</param>
    /// <returns>The samples in the window. A sensor event is never in it.</returns>
    public static IReadOnlyList<HeartRateEntry> Samples(WorkoutSession session, IReadOnlyList<HeartRateEntry> ledger)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(ledger);
        return [.. ledger.Where(entry => entry.Kind == HeartRateEntryKind.Sample && IsInside(session.ActivePeriods, entry.Receipt.Utc))];
    }

    private static bool IsInside(IReadOnlyList<ActivePeriod> periods, DateTimeOffset instant)
    {
        return periods.Any(period => instant >= period.Start && (period.End is not { } end || instant < end));
    }
}
