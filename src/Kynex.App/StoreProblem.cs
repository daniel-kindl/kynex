namespace Kynex.App;

/// <summary>Why the workout store does not open, for the recovery view.</summary>
public enum StoreProblem
{
    /// <summary>The store does not open for another reason.</summary>
    Unknown = 0,

    /// <summary>A schema step of an update failed. The recovery copy keeps the data from before the update.</summary>
    UpdateFailed = 1,

    /// <summary>The free space is too small to update the data safely. The data did not change.</summary>
    LowStorage = 2,

    /// <summary>The data comes from a newer version of Kynex. The data did not change.</summary>
    NewerData = 3,
}
