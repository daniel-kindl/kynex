namespace Kynex.Core.Progress;

/// <summary>What a personal record of an exercise compares. The measurement form of the exercise sets it.</summary>
public enum RecordKind
{
    /// <summary>The heaviest load for one rep count (weight and reps).</summary>
    HeaviestLoadForRepetitions = 0,

    /// <summary>The least assistance for one rep count (assisted reps, STR-001 step 2).</summary>
    LeastAssistance = 1,

    /// <summary>The most repetitions in one set (reps, bodyweight).</summary>
    MostRepetitions = 2,

    /// <summary>The longest duration of one set (duration).</summary>
    LongestDuration = 3,

    /// <summary>The heaviest load of one set (weight and duration).</summary>
    HeaviestLoad = 4,
}
