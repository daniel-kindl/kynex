using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.Training;

/// <summary>
/// The carry-forward rule of R5. People rarely go back down during a workout, so a changed value of a set carries to
/// the later planned sets. The rule is per field: weight, repetitions and duration.
/// </summary>
public static class SetCarryForward
{
    /// <summary>
    /// Gets the targets with the values of a reference set carried to the later ones. A later target takes a field of
    /// the reference only when the field equals the same field of the target at the position of the reference. Else the
    /// target keeps its own value. So a uniform plan carries fully, and a pyramid keeps its steps. A target at or
    /// before the position, a reference with no target at its position and a reference of another form carry nothing.
    /// </summary>
    /// <param name="targets">The targets in order.</param>
    /// <param name="position">The index of the reference set among the targets: the number of sets logged before it.</param>
    /// <param name="reference">The reference set: the current entry or the last working set, never a warm-up.</param>
    /// <returns>The targets, as many as given, with the carried values.</returns>
    public static IReadOnlyList<SetMeasurement> Apply(IReadOnlyList<SetMeasurement> targets, int position, SetMeasurement reference)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(reference);
        if (position < 0 || position >= targets.Count)
        {
            return targets;
        }

        SetMeasurement atReference = targets[position];
        return [.. targets.Select((target, index) => index > position ? Carry(target, atReference, reference) : target)];
    }

    /// <summary>Gets the values that the next set of a strength activity starts from (R5).</summary>
    /// <param name="activity">The strength activity.</param>
    /// <returns>
    /// The next target with the changed values of the last working set carried to it. Without a next target: the last
    /// set, else the last target. Null when the activity has neither.
    /// </returns>
    public static SetMeasurement? NextValues(SessionActivity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        if (activity.Sets.Count < activity.Targets.Count)
        {
            return Targets(activity, typed: null)[activity.Sets.Count];
        }

        SetMeasurement? lastTarget = activity.Targets.Count > 0 ? activity.Targets[^1] : null;
        return activity.Sets.Count > 0 ? activity.Sets[^1].Measurement : lastTarget;
    }

    /// <summary>Gets the targets of a strength activity with the carried values of the reference set.</summary>
    /// <param name="activity">The strength activity.</param>
    /// <param name="typed">The values of the current entry while the user edits it, or null when none count, such as a warm-up.</param>
    /// <returns>The targets, as many as the activity has. The reference is the entry, else the last working set.</returns>
    public static IReadOnlyList<SetMeasurement> Targets(SessionActivity activity, SetMeasurement? typed)
    {
        ArgumentNullException.ThrowIfNull(activity);
        int? index = typed is null ? ReferenceIndex(activity.Sets) : activity.Sets.Count;
        SetMeasurement? reference = typed ?? (index is { } last ? activity.Sets[last].Measurement : null);
        return index is { } position && reference is not null ? Apply(activity.Targets, position, reference) : activity.Targets;
    }

    /// <summary>Gets the index of the last working set, which is the reference for the next set. A warm-up never counts.</summary>
    /// <param name="sets">The sets logged so far, warm-ups included.</param>
    /// <returns>The index, or null when no working set is logged.</returns>
    public static int? ReferenceIndex(IReadOnlyList<WorkingSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        for (int index = sets.Count - 1; index >= 0; index--)
        {
            if (!sets[index].IsWarmup)
            {
                return index;
            }
        }

        return null;
    }

    private static SetMeasurement Carry(SetMeasurement target, SetMeasurement atReference, SetMeasurement reference)
    {
        if (target.Form != reference.Form || atReference.Form != reference.Form)
        {
            return target;
        }

        Weight? weight = Equals(target.Weight, atReference.Weight) ? reference.Weight : target.Weight;
        Repetitions? repetitions = Equals(target.Repetitions, atReference.Repetitions) ? reference.Repetitions : target.Repetitions;
        Duration? duration = Equals(target.Duration, atReference.Duration) ? reference.Duration : target.Duration;
        return SetMeasurement.TryCreate(target.Form, weight, repetitions, duration, out SetMeasurement? carried) ? carried : target;
    }
}
