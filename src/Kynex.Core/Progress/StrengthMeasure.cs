namespace Kynex.Core.Progress;

/// <summary>The value of a strength trend point. The measurement form of the exercise sets it.</summary>
public enum StrengthMeasure
{
    /// <summary>The lifted volume of the workout in kg x reps (weight and reps).</summary>
    Volume = 0,

    /// <summary>The least assistance of the workout in kg (assisted reps). Less is better.</summary>
    LeastAssistance = 1,

    /// <summary>The repetitions of the workout (reps, bodyweight).</summary>
    Repetitions = 2,

    /// <summary>The duration of the workout in seconds (duration, weight and duration).</summary>
    Duration = 3,
}
