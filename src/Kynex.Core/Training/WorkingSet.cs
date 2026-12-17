using System;

namespace Kynex.Core.Training;

/// <summary>
/// One recorded strength effort. A working set counts toward training. A warm-up set (<see cref="IsWarmup"/>) is kept
/// in history, but progress leaves it out (AC-008).
/// </summary>
/// <param name="Id">The stable identifier of the set.</param>
/// <param name="Measurement">The values of the set in the measurement form of its activity.</param>
/// <param name="CompletedAt">The UTC instant when the user completed the set.</param>
public sealed record WorkingSet(Guid Id, SetMeasurement Measurement, DateTimeOffset CompletedAt)
{
    /// <summary>Gets the initial timer duration, or null when no timer was recorded.</summary>
    public TimeSpan? InitialRest { get; init; }

    /// <summary>Gets a value indicating whether the set is a warm-up set. A warm-up set adds no volume and no record.</summary>
    public bool IsWarmup { get; init; }
}
