namespace Kynex.Core.HealthSync;

/// <summary>
/// The exercise type of a Health Connect exercise session. Kynex writes the first five. An imported session can also have
/// one of the others. The Android adapter maps each other Health Connect type to <see cref="OtherWorkout"/>.
/// </summary>
public enum HealthExerciseType
{
    /// <summary>Strength training.</summary>
    StrengthTraining = 0,

    /// <summary>Biking on a stationary bike.</summary>
    StationaryBiking = 1,

    /// <summary>Running on a treadmill.</summary>
    TreadmillRunning = 2,

    /// <summary>Walking.</summary>
    Walking = 3,

    /// <summary>A workout of another type, or of more than one type.</summary>
    OtherWorkout = 4,

    /// <summary>Biking outdoors. Kynex imports it but never writes it.</summary>
    Biking = 5,

    /// <summary>Running outdoors. Kynex imports it but never writes it.</summary>
    Running = 6,
}
