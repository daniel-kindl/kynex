namespace Kynex.Core.Progress;

/// <summary>The result of an explicit recalculation with the current zones.</summary>
public enum ZoneRecalculation
{
    /// <summary>The store committed a new derived zone view.</summary>
    Applied = 0,

    /// <summary>The store has no such workout.</summary>
    NotFound = 1,

    /// <summary>The workout is not completed. An open workout keeps the snapshot of its start.</summary>
    InvalidState = 2,

    /// <summary>The current settings have no maximum heart rate. Nothing changed.</summary>
    NotConfigured = 3,

    /// <summary>The store could not commit. Nothing changed.</summary>
    StoreFailed = 4,
}
