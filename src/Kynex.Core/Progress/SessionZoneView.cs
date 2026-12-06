using System;

namespace Kynex.Core.Progress;

/// <summary>
/// A stored zone view of a workout (HR-001 step 6). Revision 0 is the snapshot that the workout froze when it started.
/// A recalculation adds the next revision, a derived view. No view ever changes.
/// </summary>
/// <param name="Revision">The revision of the view, from 0.</param>
/// <param name="Zones">The zone thresholds.</param>
/// <param name="CreatedAt">The time at which Kynex stored the view.</param>
public sealed record SessionZoneView(int Revision, ZoneSnapshot Zones, DateTimeOffset CreatedAt)
{
    /// <summary>Gets a value indicating whether a recalculation added the view after the start.</summary>
    public bool IsDerived => Revision > 0;
}
