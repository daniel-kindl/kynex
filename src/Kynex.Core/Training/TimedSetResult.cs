namespace Kynex.Core.Training;

/// <summary>The measured time of a timed set that ended.</summary>
/// <param name="Seconds">The time in whole seconds: the target when the set ended there, else the real time.</param>
/// <param name="ReachedTarget">True when the set ended by itself at the target.</param>
public readonly record struct TimedSetResult(int Seconds, bool ReachedTarget);
