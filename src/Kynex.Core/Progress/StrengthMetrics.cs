using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>
/// Strength analytics from stored workouts (STR-001, AC-008, AC-025). Only the working sets of completed workouts count:
/// a warm-up set, an open workout and a discarded workout add nothing. Each result comes from the sets at the time of the
/// call, so a correction or a deletion changes the next result. The calculation never changes a workout.
/// </summary>
public static class StrengthMetrics
{
    /// <summary>
    /// Gets the lifted volume of a set in kg x reps. Weight and reps: the load times the reps. Bodyweight: the added load
    /// times the reps, and 0 with no added load, so Kynex invents no body mass. Assistance is not a lifted load, and a
    /// form with no reps has no volume.
    /// </summary>
    /// <param name="set">The set.</param>
    /// <returns>The volume, or 0.</returns>
    public static decimal LiftedVolume(WorkingSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        SetMeasurement measurement = set.Measurement;
        return measurement.Form is MeasurementForm.WeightAndReps or MeasurementForm.Bodyweight
            && measurement.Weight is { } weight
            && measurement.Repetitions is { } repetitions
            ? weight.Kilograms * repetitions.Count
            : 0m;
    }

    /// <summary>
    /// Gets the lifted volume of the working sets of completed workouts, in total and for each primary muscle group. Each
    /// set splits its volume equally among the primary groups of its exercise. A secondary group gets no share.
    /// </summary>
    /// <param name="sessions">The workouts.</param>
    /// <returns>The volume.</returns>
    public static StrengthVolume Volume(IEnumerable<WorkoutSession> sessions)
    {
        decimal total = 0m;
        decimal unassigned = 0m;
        Dictionary<MuscleGroup, decimal> byMuscle = [];
        foreach (SetEntry entry in WorkingSets(sessions))
        {
            decimal volume = LiftedVolume(entry.Set);
            if (volume == 0m)
            {
                continue;
            }

            total += volume;
            IReadOnlyList<MuscleGroup> primary = MuscleGroups.For(entry.Exercise).Primary;
            if (primary.Count == 0)
            {
                unassigned += volume;
                continue;
            }

            decimal share = volume / primary.Count;
            foreach (MuscleGroup group in primary)
            {
                byMuscle[group] = byMuscle.GetValueOrDefault(group) + share;
            }
        }

        return new StrengthVolume(total, byMuscle, unassigned);
    }

    /// <summary>
    /// Gets the personal records of an exercise. Weight and reps: the heaviest load for each rep count. Assisted reps: the
    /// least assistance for each rep count. Reps and bodyweight: the most reps. Duration: the longest duration. Weight and
    /// duration: the heaviest load. A tie goes to the set that was completed first, then to the lower workout identifier,
    /// then to the earlier activity and set position, so the input order never changes the result.
    /// </summary>
    /// <param name="sessions">The workouts.</param>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The records, by kind and then by rep count.</returns>
    public static IReadOnlyList<StrengthRecord> Records(IEnumerable<WorkoutSession> sessions, ExerciseKey exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return Records(WorkingSets(sessions)
            .Where(entry => ExerciseKey.Of(entry.Exercise) == exercise)
            .Select(static entry => new ExerciseSet(entry.Session.Id, entry.ActivityIndex, entry.SetIndex, entry.Set)));
    }

    /// <summary>
    /// Gets the personal records of an exercise from its sets in the completed workouts, as
    /// <see cref="Records(IEnumerable{WorkoutSession}, ExerciseKey)"/> gives them from the workouts. A warm-up set adds
    /// nothing.
    /// </summary>
    /// <param name="sets">The sets of the exercise in the completed workouts, in any order.</param>
    /// <returns>The records, by kind and then by rep count.</returns>
    public static IReadOnlyList<StrengthRecord> Records(IEnumerable<ExerciseSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        Dictionary<(RecordKind Kind, int? Repetitions), (ExerciseSet Entry, decimal Score)> best = [];
        foreach (ExerciseSet entry in sets.Where(static entry => !entry.Set.IsWarmup))
        {
            (RecordKind kind, int? repetitions, decimal score) = Score(entry.Set.Measurement);
            if (!best.TryGetValue((kind, repetitions), out (ExerciseSet Entry, decimal Score) current)
                || score > current.Score
                || (score == current.Score && Compare(entry, current.Entry) < 0))
            {
                best[(kind, repetitions)] = (entry, score);
            }
        }

        return [.. best
            .OrderBy(static pair => pair.Key.Kind)
            .ThenBy(static pair => pair.Key.Repetitions)
            .Select(static pair => new StrengthRecord(
                pair.Key.Kind,
                pair.Key.Repetitions,
                pair.Value.Entry.Set.Measurement,
                pair.Value.Entry.SessionId,
                pair.Value.Entry.Set.Id,
                pair.Value.Entry.Set.CompletedAt))];
    }

    /// <summary>
    /// Gets one value of an exercise for each completed workout that has a working set of it, the oldest workout first.
    /// Weight and reps: the volume. Assisted reps: the least assistance. Reps and bodyweight: the reps. Duration forms: the
    /// seconds.
    /// </summary>
    /// <param name="sessions">The workouts.</param>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The points.</returns>
    public static IReadOnlyList<StrengthPoint> Trend(IEnumerable<WorkoutSession> sessions, ExerciseKey exercise)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        return [.. WorkingSets(sessions)
            .Where(entry => ExerciseKey.Of(entry.Exercise) == exercise)
            .GroupBy(static entry => entry.Session)
            .Select(static group => ToPoint(group.Key, [.. group.Select(static entry => entry.Set)], MeasureOf(group.First().Exercise.Form)))
            .OrderBy(static point => point.StartedAt)
            .ThenBy(static point => point.SessionId)];
    }

    /// <summary>Gets each exercise with a working set in a completed workout once, with the snapshot of its newest workout.</summary>
    /// <param name="sessions">The workouts.</param>
    /// <returns>The exercises, in no set order.</returns>
    public static IReadOnlyList<ExerciseSnapshot> Exercises(IEnumerable<WorkoutSession> sessions)
    {
        return [.. WorkingSets(sessions)
            .GroupBy(static entry => ExerciseKey.Of(entry.Exercise))
            .Select(static group => group.MaxBy(static entry => entry.Session.StartedAt)!.Exercise)];
    }

    /// <summary>Gets the measure of the trend of an exercise in a measurement form.</summary>
    /// <param name="form">The measurement form.</param>
    /// <returns>The measure.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The form is not a defined value.</exception>
    public static StrengthMeasure MeasureOf(MeasurementForm form)
    {
        return form switch
        {
            MeasurementForm.WeightAndReps => StrengthMeasure.Volume,
            MeasurementForm.AssistedReps => StrengthMeasure.LeastAssistance,
            MeasurementForm.Reps or MeasurementForm.Bodyweight => StrengthMeasure.Repetitions,
            MeasurementForm.Duration or MeasurementForm.WeightAndDuration => StrengthMeasure.Duration,
            _ => throw new ArgumentOutOfRangeException(nameof(form), form, message: null),
        };
    }

    private static StrengthPoint ToPoint(WorkoutSession session, IReadOnlyList<WorkingSet> sets, StrengthMeasure measure)
    {
        decimal value = measure switch
        {
            StrengthMeasure.Volume => sets.Sum(LiftedVolume),
            StrengthMeasure.LeastAssistance => sets.Min(static set => set.Measurement.Weight?.Kilograms ?? 0m),
            StrengthMeasure.Repetitions => sets.Sum(static set => set.Measurement.Repetitions?.Count ?? 0),
            StrengthMeasure.Duration => sets.Sum(static set => set.Measurement.Duration?.Seconds ?? 0),
            _ => throw new ArgumentOutOfRangeException(nameof(measure), measure, message: null),
        };
        return new StrengthPoint(session.Id, session.StartedAt!.Value, measure, value);
    }

    private static (RecordKind Kind, int? Repetitions, decimal Score) Score(SetMeasurement measurement)
    {
        decimal kilograms = measurement.Weight?.Kilograms ?? 0m;
        int repetitions = measurement.Repetitions?.Count ?? 0;
        return measurement.Form switch
        {
            MeasurementForm.WeightAndReps => (RecordKind.HeaviestLoadForRepetitions, repetitions, kilograms),
            MeasurementForm.AssistedReps => (RecordKind.LeastAssistance, repetitions, -kilograms),
            MeasurementForm.Reps or MeasurementForm.Bodyweight => (RecordKind.MostRepetitions, null, repetitions),
            MeasurementForm.Duration => (RecordKind.LongestDuration, null, measurement.Duration?.Seconds ?? 0),
            MeasurementForm.WeightAndDuration => (RecordKind.HeaviestLoad, null, kilograms),
            _ => throw new ArgumentOutOfRangeException(nameof(measurement), measurement.Form, message: null),
        };
    }

    /// <summary>Orders two sets for a tie: the completion time, then the workout identifier, then the place.</summary>
    /// <param name="left">The first set.</param>
    /// <param name="right">The second set.</param>
    /// <returns>Less than 0 when the first set comes first.</returns>
    private static int Compare(ExerciseSet left, ExerciseSet right)
    {
        int order = left.Set.CompletedAt.CompareTo(right.Set.CompletedAt);
        if (order == 0)
        {
            order = left.SessionId.CompareTo(right.SessionId);
        }

        if (order == 0)
        {
            order = left.ActivityPlace.CompareTo(right.ActivityPlace);
        }

        return order == 0 ? left.SetPlace.CompareTo(right.SetPlace) : order;
    }

    /// <summary>Gets each working set of the completed workouts with its workout, its exercise and its position.</summary>
    /// <param name="sessions">The workouts.</param>
    /// <returns>The working sets in workout, activity and set order.</returns>
    private static IEnumerable<SetEntry> WorkingSets(IEnumerable<WorkoutSession> sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        return Iterate(sessions);
    }

    private static IEnumerable<SetEntry> Iterate(IEnumerable<WorkoutSession> sessions)
    {
        foreach (WorkoutSession session in sessions.Where(static session => session.State == WorkoutSessionState.Completed))
        {
            for (int activityIndex = 0; activityIndex < session.Activities.Count; activityIndex++)
            {
                SessionActivity activity = session.Activities[activityIndex];
                if (activity.IsCardio)
                {
                    continue;
                }

                for (int setIndex = 0; setIndex < activity.Sets.Count; setIndex++)
                {
                    WorkingSet set = activity.Sets[setIndex];
                    if (!set.IsWarmup)
                    {
                        yield return new SetEntry(session, activity.Exercise, activityIndex, setIndex, set);
                    }
                }
            }
        }
    }

    /// <summary>A working set with its workout, its exercise and its position in the workout.</summary>
    /// <param name="Session">The workout.</param>
    /// <param name="Exercise">The exercise snapshot of the activity.</param>
    /// <param name="ActivityIndex">The position of the activity in the workout.</param>
    /// <param name="SetIndex">The position of the set in the activity.</param>
    /// <param name="Set">The set.</param>
    private sealed record SetEntry(WorkoutSession Session, ExerciseSnapshot Exercise, int ActivityIndex, int SetIndex, WorkingSet Set);
}
