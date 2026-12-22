namespace Kynex.Core.Progress;

/// <summary>What the exercise page shows for each workout. The measurement form of the exercise sets which ones it has.</summary>
public enum ExerciseMetric
{
    /// <summary>The best estimated one-rep maximum in kilograms. It is derived, not measured.</summary>
    EstimatedOneRepMax = 0,

    /// <summary>The heaviest weight in kilograms.</summary>
    TopWeight = 1,

    /// <summary>The sum of weight × reps in kilograms.</summary>
    Volume = 2,

    /// <summary>The least assistance in kilograms. Less is better.</summary>
    LeastAssistance = 3,

    /// <summary>The most reps in one set.</summary>
    MostRepetitions = 4,

    /// <summary>The sum of the reps.</summary>
    TotalRepetitions = 5,

    /// <summary>The longest set in seconds.</summary>
    LongestDuration = 6,

    /// <summary>The sum of the durations in seconds.</summary>
    TotalDuration = 7,
}
