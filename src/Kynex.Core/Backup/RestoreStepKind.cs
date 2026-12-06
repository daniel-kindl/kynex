namespace Kynex.Core.Backup;

/// <summary>What the restore writes for one record.</summary>
public enum RestoreStepKind
{
    /// <summary>Write the record of the file with its identifier.</summary>
    Insert = 0,

    /// <summary>Write the record of the file in place of the local record.</summary>
    Overwrite = 1,

    /// <summary>Write the record of the file with a new identifier.</summary>
    InsertCopy = 2,

    /// <summary>Delete the local record. A workout gets a tombstone.</summary>
    Delete = 3,

    /// <summary>Move the local workout to a new identifier, and then delete the workout with its original identifier.</summary>
    MoveThenDelete = 4,

    /// <summary>Keep the tombstone of the file.</summary>
    InsertTombstone = 5,
}
