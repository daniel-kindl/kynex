using System;

namespace Kynex.Core.HealthSync;

/// <summary>The Health Connect permissions that the sync uses. The user grants or revokes each one in Health Connect.</summary>
[Flags]
public enum HealthPermissions
{
    /// <summary>No permission.</summary>
    None = 0,

    /// <summary>Write exercise sessions. The export needs it.</summary>
    ExerciseWrite = 1,

    /// <summary>Write heart rate. The export needs it.</summary>
    HeartRateWrite = 2,

    /// <summary>Each permission that the export needs.</summary>
    Export = ExerciseWrite | HeartRateWrite,

    /// <summary>Read exercise sessions. The import needs it.</summary>
    ExerciseRead = 4,

    /// <summary>Each permission that the sync uses.</summary>
    All = Export | ExerciseRead,
}
