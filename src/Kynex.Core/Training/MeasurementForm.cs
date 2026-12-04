namespace Kynex.Core.Training;

/// <summary>The values that a set of an exercise records.</summary>
public enum MeasurementForm
{
    /// <summary>A lifted weight and a number of repetitions.</summary>
    WeightAndReps = 0,

    /// <summary>A number of repetitions only.</summary>
    Reps = 1,

    /// <summary>An assistance weight and a number of repetitions. The assistance is not a lifted load.</summary>
    AssistedReps = 2,

    /// <summary>A duration only.</summary>
    Duration = 3,

    /// <summary>A held or carried weight and a duration.</summary>
    WeightAndDuration = 4,

    /// <summary>A number of repetitions with the body as the load, and an optional added load.</summary>
    Bodyweight = 5,
}
