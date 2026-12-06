namespace Kynex.Core.Backup;

/// <summary>How a restore treats the local data.</summary>
public enum RestoreMode
{
    /// <summary>Keep the local records. Add the records of the file, and ask for each record that is different on both sides.</summary>
    Merge = 0,

    /// <summary>Make the local history the same as the file. A local record that the file does not have is removed.</summary>
    Replace = 1,
}
