using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.Training;

/// <summary>
/// The values of a finished workout that a History row shows (R-024): its start, its end, its active time, its stored
/// UTC offset and its size. The store reads them for all workouts at once, with no sets and no heart rate.
/// </summary>
/// <param name="Id">The workout.</param>
/// <param name="StartedAt">The first start.</param>
/// <param name="EndedAt">The end of the last active period.</param>
/// <param name="ActiveDuration">The time in the active periods, with no paused time.</param>
/// <param name="UtcOffset">The UTC offset of the start, or null when the store kept none.</param>
/// <param name="ActivityCount">The number of strength and cardio activities.</param>
/// <param name="SetCount">The number of sets, warm-up sets included.</param>
/// <param name="Activities">The activities in their order, for the names in the row.</param>
public sealed record WorkoutSummary(Guid Id, DateTimeOffset StartedAt, DateTimeOffset EndedAt, TimeSpan ActiveDuration, TimeSpan? UtcOffset, int ActivityCount, int SetCount, IReadOnlyList<SummaryActivity> Activities)
{
    /// <summary>Gets the summary of a workout that ended.</summary>
    /// <param name="session">The workout.</param>
    /// <returns>The summary.</returns>
    /// <exception cref="ArgumentException">The workout did not end.</exception>
    public static WorkoutSummary Of(WorkoutSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session is { StartedAt: { } start, EndedAt: { } end }
            ? new WorkoutSummary(
                session.Id,
                start,
                end,
                session.GetActiveDuration(end),
                session.UtcOffset,
                session.Activities.Count,
                session.Activities.Sum(static activity => activity.Sets.Count),
                [.. session.Activities.Select(static activity => new SummaryActivity(activity.ExerciseName, activity.Cardio?.Type))])
            : throw new ArgumentException("Only a workout that ended has a summary.", nameof(session));
    }

    /// <summary>Compares two summaries by value, the activities in order included.</summary>
    /// <param name="other">The other summary.</param>
    /// <returns>True when all values are equal.</returns>
    public bool Equals(WorkoutSummary? other)
    {
        return other is not null
            && Id == other.Id
            && StartedAt == other.StartedAt
            && EndedAt == other.EndedAt
            && ActiveDuration == other.ActiveDuration
            && UtcOffset == other.UtcOffset
            && ActivityCount == other.ActivityCount
            && SetCount == other.SetCount
            && Activities.SequenceEqual(other.Activities);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(Id, StartedAt, EndedAt, ActiveDuration, UtcOffset, ActivityCount, SetCount, Activities.Count);
    }
}
