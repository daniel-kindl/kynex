using System;
using System.Collections.Generic;

namespace Kynex.Core.HeartRate;

/// <summary>
/// A gap in which Kynex did not record because the recording ended with no stop, for example because the process
/// ended (AC-020, invariant 5). Kynex cannot know when the process ended, so the gap starts at the last stored entry.
/// </summary>
/// <param name="From">The receipt time of the last entry before the interruption.</param>
/// <param name="To">The time at which the recording started again.</param>
public sealed record HeartRateInterruption(DateTimeOffset From, DateTimeOffset To)
{
    /// <summary>Finds each interruption in a ledger, in ledger order.</summary>
    /// <param name="ledger">The ledger of one session, in the order of receipt.</param>
    /// <returns>The interruptions. An interruption with no entry before it has no known start and is left out.</returns>
    public static IReadOnlyList<HeartRateInterruption> Find(IReadOnlyList<HeartRateEntry> ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        List<HeartRateInterruption> gaps = [];
        for (int index = 1; index < ledger.Count; index++)
        {
            if (ledger[index].Kind == HeartRateEntryKind.Interrupted)
            {
                gaps.Add(new HeartRateInterruption(ledger[index - 1].Receipt.Utc, ledger[index].Receipt.Utc));
            }
        }

        return gaps;
    }
}
