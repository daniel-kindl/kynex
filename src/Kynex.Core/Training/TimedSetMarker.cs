using System;

namespace Kynex.Core.Training;

/// <summary>
/// The note that a timed set started (R24). Kynex writes it at Start and removes it when the set is saved, stopped or
/// discarded. A marker that a new process finds means that the process ended while the set ran, so no set was saved.
/// </summary>
/// <param name="SessionId">The open session.</param>
/// <param name="ActivityId">The activity of the set.</param>
/// <param name="SetNumber">The number of the set in its activity, from one.</param>
public sealed record TimedSetMarker(Guid SessionId, Guid ActivityId, int SetNumber);
