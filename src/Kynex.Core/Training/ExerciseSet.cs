using System;

namespace Kynex.Core.Training;

/// <summary>
/// A set of one exercise in a completed workout, with the place of its activity and of the set in the workout. The
/// places only order the sets of one workout: they need not count from 0.
/// </summary>
/// <param name="SessionId">The workout.</param>
/// <param name="ActivityPlace">The place of the activity in the workout.</param>
/// <param name="SetPlace">The place of the set in the activity.</param>
/// <param name="Set">The set. It can be a warm-up set.</param>
public sealed record ExerciseSet(Guid SessionId, long ActivityPlace, long SetPlace, WorkingSet Set);
