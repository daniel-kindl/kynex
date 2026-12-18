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
        return Carry(
            targets,
            new Source<Weight>(position, reference.Weight, reference.Form),
            new Source<Repetitions>(position, reference.Repetitions, reference.Form),
            new Source<Duration>(position, reference.Duration, reference.Form));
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
            return Targets(activity, SetEdits.None)[activity.Sets.Count];
        }

        SetMeasurement? lastTarget = activity.Targets.Count > 0 ? activity.Targets[^1] : null;
        return activity.Sets.Count > 0 ? activity.Sets[^1].Measurement : lastTarget;
    }

    /// <summary>
    /// Gets the targets of a strength activity with the carried values. Each field has its own reference: the entry when
    /// the user changed that field, else the last working set.
    /// </summary>
    /// <param name="activity">The strength activity.</param>
    /// <param name="edits">The fields of the current entry that the user changed.</param>
    /// <returns>The targets, as many as the activity has.</returns>
    public static IReadOnlyList<SetMeasurement> Targets(SessionActivity activity, SetEdits edits)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(edits);
        int? index = ReferenceIndex(activity.Sets);
        SetMeasurement? logged = index is { } last ? activity.Sets[last].Measurement : null;
        return Carry(
            activity.Targets,
            edits.WeightEdited ? new Source<Weight>(activity.Sets.Count, edits.Weight, Form: null) : Logged(index, logged, logged?.Weight),
            edits.RepsEdited ? new Source<Repetitions>(activity.Sets.Count, edits.Repetitions, Form: null) : Logged(index, logged, logged?.Repetitions),
            edits.DurationEdited ? new Source<Duration>(activity.Sets.Count, edits.Duration, Form: null) : Logged(index, logged, logged?.Duration));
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

    private static Source<T>? Logged<T>(int? index, SetMeasurement? logged, T? value)
        where T : class
    {
        return index is { } position && logged is not null ? new Source<T>(position, value, logged.Form) : null;
    }

    private static IReadOnlyList<SetMeasurement> Carry(IReadOnlyList<SetMeasurement> targets, Source<Weight>? weight, Source<Repetitions>? repetitions, Source<Duration>? duration)
    {
        return [.. targets.Select((target, index) =>
        {
            Weight? carriedWeight = Resolve(targets, index, weight, static measurement => measurement.Weight);
            Repetitions? carriedRepetitions = Resolve(targets, index, repetitions, static measurement => measurement.Repetitions);
            Duration? carriedDuration = Resolve(targets, index, duration, static measurement => measurement.Duration);
            return SetMeasurement.TryCreate(target.Form, carriedWeight, carriedRepetitions, carriedDuration, out SetMeasurement? carried) ? carried : target;
        })];
    }

    private static T? Resolve<T>(IReadOnlyList<SetMeasurement> targets, int index, Source<T>? source, Func<SetMeasurement, T?> field)
        where T : class
    {
        // A later target takes the value of the source only when its own field equals the field of the target at the source.
        SetMeasurement target = targets[index];
        if (source is not { } reference || reference.Position < 0 || index <= reference.Position || reference.Position >= targets.Count)
        {
            return field(target);
        }

        SetMeasurement atReference = targets[reference.Position];
        bool sameForm = reference.Form is null ? target.Form == atReference.Form : target.Form == reference.Form && atReference.Form == reference.Form;
        return sameForm && Equals(field(target), field(atReference)) ? reference.Value : field(target);
    }

    private readonly record struct Source<T>(int Position, T? Value, MeasurementForm? Form)
        where T : class;
}
