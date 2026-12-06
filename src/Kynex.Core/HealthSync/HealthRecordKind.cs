namespace Kynex.Core.HealthSync;

/// <summary>The kind of a Health Connect record that Kynex writes.</summary>
public enum HealthRecordKind
{
    /// <summary>An exercise session record: one completed Kynex workout.</summary>
    ExerciseSession = 0,

    /// <summary>A heart rate record: a part of the valid heart rate samples of one completed Kynex workout.</summary>
    HeartRate = 1,
}
