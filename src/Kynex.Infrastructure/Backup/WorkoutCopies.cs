using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Training;

namespace Kynex.Infrastructure.Backup;

/// <summary>Makes a copy of a completed workout or a routine with another identifier, another revision or new child identifiers.</summary>
internal static class WorkoutCopies
{
    /// <summary>Gives the identifiers of the activities and the sets of a workout.</summary>
    /// <param name="session">The workout.</param>
    /// <returns>The identifiers.</returns>
    public static IEnumerable<Guid> ChildIds(WorkoutSession session)
    {
        return session.Activities.SelectMany(static activity => activity.Sets.Select(static set => set.Id).Prepend(activity.Id));
    }

    /// <summary>Gives a completed workout with another identifier and revision.</summary>
    /// <param name="session">The workout.</param>
    /// <param name="id">The identifier of the copy.</param>
    /// <param name="revision">The revision of the copy.</param>
    /// <param name="newChildIds">True to give each activity and each set a new identifier.</param>
    /// <returns>The copy.</returns>
    public static WorkoutSession Copy(WorkoutSession session, Guid id, long revision, bool newChildIds)
    {
        Func<Guid, Guid> childId = newChildIds ? static _ => Guid.NewGuid() : static original => original;
        List<SessionActivity> activities = [.. session.Activities.Select(activity => activity.Cardio is { } cardio
            ? new SessionActivity(childId(activity.Id), cardio, activity.CardioPeriod)
            : new SessionActivity(
                childId(activity.Id),
                activity.Exercise!,
                activity.Sets.Select(set => set with { Id = childId(set.Id) }),
                activity.Targets,
                activity.RoutineRest))];
        return WorkoutSession.Restore(
            id,
            WorkoutSessionState.Completed,
            session.ActivePeriods,
            activities,
            rest: null,
            new SessionMetadata(revision, session.Notes, session.UtcOffset));
    }

    /// <summary>Gives a routine with a new identifier and new activity identifiers.</summary>
    /// <param name="routine">The routine.</param>
    /// <returns>The copy.</returns>
    public static Routine Copy(Routine routine)
    {
        return Routine.Restore(Guid.NewGuid(), routine.Name, routine.Activities.Select(static activity => activity.CardioType is { } cardio
            ? new RoutineActivity(Guid.NewGuid(), cardio)
            : new RoutineActivity(Guid.NewGuid(), activity.Exercise!, activity.Targets, activity.Rest)));
    }
}
