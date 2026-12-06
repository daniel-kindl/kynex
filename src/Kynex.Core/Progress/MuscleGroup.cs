namespace Kynex.Core.Progress;

/// <summary>A muscle group that an exercise trains. Strength analytics split lifted volume among them (STR-001).</summary>
public enum MuscleGroup
{
    /// <summary>The chest.</summary>
    Chest = 0,

    /// <summary>The upper and the lower back.</summary>
    Back = 1,

    /// <summary>The shoulders.</summary>
    Shoulders = 2,

    /// <summary>The biceps.</summary>
    Biceps = 3,

    /// <summary>The triceps.</summary>
    Triceps = 4,

    /// <summary>The forearms and the grip.</summary>
    Forearms = 5,

    /// <summary>The abdominal muscles and the trunk.</summary>
    Core = 6,

    /// <summary>The front of the thighs.</summary>
    Quadriceps = 7,

    /// <summary>The back of the thighs.</summary>
    Hamstrings = 8,

    /// <summary>The glutes.</summary>
    Glutes = 9,

    /// <summary>The calves.</summary>
    Calves = 10,
}
