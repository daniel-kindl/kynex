using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Kynex.Core.Training;

/// <summary>
/// A reusable workout definition: a name and ordered activities with their targets. A routine is separate from
/// each workout session. A change to a routine never changes a session, and a change to a session never changes a routine.
/// </summary>
public sealed class Routine
{
    private readonly List<RoutineActivity> _activities;

    private Routine(Guid id, string name, IEnumerable<RoutineActivity> activities)
    {
        Id = id;
        Name = name;
        _activities = [.. activities];
    }

    /// <summary>Gets the stable identifier of the routine.</summary>
    public Guid Id { get; }

    /// <summary>Gets the name of the routine.</summary>
    public string Name { get; private set; }

    /// <summary>Gets the activities, in order.</summary>
    public IReadOnlyList<RoutineActivity> Activities => _activities;

    /// <summary>Creates an empty routine.</summary>
    /// <param name="id">The stable identifier of the routine.</param>
    /// <param name="name">The name of the routine.</param>
    /// <returns>The routine.</returns>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    public static Routine Create(Guid id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new Routine(id, name, []);
    }

    /// <summary>Restores a stored routine.</summary>
    /// <param name="id">The routine identifier.</param>
    /// <param name="name">The stored name.</param>
    /// <param name="activities">The stored activities, in order.</param>
    /// <returns>The routine.</returns>
    /// <exception cref="InvalidDataException">The name is empty, or an activity identifier is in the routine more than once.</exception>
    public static Routine Restore(Guid id, string name, IEnumerable<RoutineActivity> activities)
    {
        ArgumentNullException.ThrowIfNull(activities);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidDataException("The stored routine has no name.");
        }

        Routine routine = new(id, name, activities.Select(static activity => Copy(activity)));
        HashSet<Guid> ids = [];
        return routine._activities.TrueForAll(activity => ids.Add(activity.Id))
            ? routine
            : throw new InvalidDataException("The stored routine has an activity identifier more than once.");
    }

    /// <summary>Renames the routine.</summary>
    /// <param name="name">The new name.</param>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    /// <summary>Adds an exercise as the last activity. The activity keeps a snapshot of the exercise and has no targets.</summary>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="exercise">The catalog exercise.</param>
    /// <returns>The result of the change.</returns>
    public RoutineChange AddActivity(Guid activityId, ExerciseDefinition exercise)
    {
        ExerciseSnapshot snapshot = ExerciseSnapshot.Of(exercise);
        if (_activities.Exists(activity => activity.Id == activityId))
        {
            return RoutineChange.DuplicateIdentifier;
        }

        _activities.Add(new RoutineActivity(activityId, snapshot, []));
        return RoutineChange.Applied;
    }

    /// <summary>Adds an activity with targets as the last activity: an exercise snapshot from a workout session.</summary>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="exercise">The snapshot of the exercise.</param>
    /// <param name="targets">The targets, in order, in the measurement form of the exercise.</param>
    /// <returns>The result of the change.</returns>
    public RoutineChange AddActivity(Guid activityId, ExerciseSnapshot exercise, IEnumerable<SetMeasurement> targets)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(targets);
        SetMeasurement[] values = [.. targets];
        if (_activities.Exists(activity => activity.Id == activityId))
        {
            return RoutineChange.DuplicateIdentifier;
        }

        if (!SetMeasurement.AllHaveForm(values, exercise.Form))
        {
            return RoutineChange.FormMismatch;
        }

        _activities.Add(new RoutineActivity(activityId, exercise, values));
        return RoutineChange.Applied;
    }

    /// <summary>Adds a cardio activity as the last activity. It has the cardio type only, and no targets or rest.</summary>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="type">The kind of cardio.</param>
    /// <returns>The result of the change.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The cardio type is not defined.</exception>
    public RoutineChange AddCardioActivity(Guid activityId, CardioType type)
    {
        RoutineActivity activity = new(activityId, type);
        if (_activities.Exists(existing => existing.Id == activityId))
        {
            return RoutineChange.DuplicateIdentifier;
        }

        _activities.Add(activity);
        return RoutineChange.Applied;
    }

    /// <summary>Removes an activity and its targets.</summary>
    /// <param name="activityId">The activity to remove.</param>
    /// <returns>The result of the change.</returns>
    public RoutineChange RemoveActivity(Guid activityId)
    {
        int index = _activities.FindIndex(activity => activity.Id == activityId);
        if (index < 0)
        {
            return RoutineChange.UnknownActivity;
        }

        _activities.RemoveAt(index);
        return RoutineChange.Applied;
    }

    /// <summary>Moves an activity to a new position. The other activities keep their order.</summary>
    /// <param name="activityId">The activity to move.</param>
    /// <param name="position">The new zero-based position of the activity.</param>
    /// <returns>The result of the change.</returns>
    public RoutineChange MoveActivity(Guid activityId, int position)
    {
        int index = _activities.FindIndex(activity => activity.Id == activityId);
        if (index < 0)
        {
            return RoutineChange.UnknownActivity;
        }

        if (!OrderedItems.Contains(_activities, position))
        {
            return RoutineChange.InvalidPosition;
        }

        OrderedItems.Move(_activities, index, position);
        return RoutineChange.Applied;
    }

    /// <summary>Replaces the targets of an activity.</summary>
    /// <param name="activityId">The activity.</param>
    /// <param name="targets">The new targets, in order, in the measurement form of the activity.</param>
    /// <returns>The result of the change.</returns>
    public RoutineChange SetTargets(Guid activityId, IEnumerable<SetMeasurement> targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        SetMeasurement[] values = [.. targets];
        RoutineActivity? activity = _activities.Find(candidate => candidate.Id == activityId);
        if (activity is null)
        {
            return RoutineChange.UnknownActivity;
        }

        if (activity.IsCardio || !SetMeasurement.AllHaveForm(values, activity.Form.Value))
        {
            return RoutineChange.FormMismatch;
        }

        activity.ReplaceTargets(values);
        return RoutineChange.Applied;
    }

    /// <summary>Sets the rest after each set of an activity. It comes before the exercise and global defaults.</summary>
    /// <param name="activityId">The activity.</param>
    /// <param name="rest">The rest, or null to use the exercise or global default.</param>
    /// <returns>The result of the change.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The rest is not whole seconds from zero to one day.</exception>
    public RoutineChange SetActivityRest(Guid activityId, TimeSpan? rest)
    {
        RestTimer.RequireValidOrNone(rest, nameof(rest));

        RoutineActivity? activity = _activities.Find(candidate => candidate.Id == activityId);
        if (activity is null)
        {
            return RoutineChange.UnknownActivity;
        }

        if (activity.IsCardio)
        {
            return RoutineChange.FormMismatch;
        }

        activity.ReplaceRest(rest);
        return RoutineChange.Applied;
    }

    private static RoutineActivity Copy(RoutineActivity activity)
    {
        return activity.IsCardio
            ? new RoutineActivity(activity.Id, activity.CardioType.Value)
            : new RoutineActivity(activity.Id, activity.Exercise, activity.Targets, activity.Rest);
    }
}
