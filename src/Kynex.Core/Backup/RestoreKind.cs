namespace Kynex.Core.Backup;

/// <summary>The kind of a record that a restore compares.</summary>
public enum RestoreKind
{
    /// <summary>A completed workout with its ledger and zone views, or its tombstone.</summary>
    Workout = 0,

    /// <summary>A routine.</summary>
    Routine = 1,

    /// <summary>A custom exercise.</summary>
    Exercise = 2,

    /// <summary>All settings as one record.</summary>
    Settings = 3,

    /// <summary>The weekly schedule as one record.</summary>
    Schedule = 4,
}
