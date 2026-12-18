using System;
using Kynex.Core.Training;

namespace Kynex.App;

/// <summary>
/// The outcome of a timed set that ended while no workout screen showed it: the result of the save, what the set measured and
/// its warm-up mark. The next workout screen applies it as an on-screen end would.
/// </summary>
/// <param name="SessionId">The workout.</param>
/// <param name="ActivityId">The activity of the set.</param>
/// <param name="Result">The result of the save.</param>
/// <param name="Seconds">The measured time.</param>
/// <param name="Measurement">The full values of the set, with the weight from Start and the measured time, or null.</param>
/// <param name="IsWarmup">True for a warm-up set.</param>
internal sealed record TimedSetOutcome(Guid SessionId, Guid ActivityId, SessionCommandOutcome Result, int Seconds, SetMeasurement? Measurement, bool IsWarmup)
{
    /// <summary>Gets a value indicating whether the store saved the set.</summary>
    public bool IsSaved => Result == SessionCommandOutcome.Applied;
}
