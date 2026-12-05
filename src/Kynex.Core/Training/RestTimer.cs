using System;

namespace Kynex.Core.Training;

/// <summary>
/// The rest after a recorded set. The remaining time is the duration minus the active session time since the start, so a
/// session pause freezes it. Kynex stores only these values and calculates the remaining time when it is read.
/// </summary>
/// <param name="ActivityId">The activity of the set that started the rest.</param>
/// <param name="StartedAt">The start instant.</param>
/// <param name="Duration">The duration in whole seconds, with the adjustments of this rest.</param>
public sealed record RestTimer(Guid ActivityId, DateTimeOffset StartedAt, TimeSpan Duration);
