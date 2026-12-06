using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>A completed workout with the heart rate that its current zone view gives.</summary>
/// <param name="Session">The workout.</param>
/// <param name="HeartRate">The heart rate by HR-001 with the current zone view.</param>
/// <param name="Original">The snapshot of the start, or null for a workout from before zone snapshots.</param>
/// <param name="Current">The newest view, or null when the workout has none. It gives the zones of <see cref="HeartRate"/>.</param>
public sealed record WorkoutProgress(WorkoutSession Session, HeartRateSummary HeartRate, SessionZoneView? Original, SessionZoneView? Current);
