namespace Kynex.Core.Backup;

/// <summary>What a restore does with one record.</summary>
public enum RestoreAction
{
    /// <summary>The record is the same on both sides. Nothing changes.</summary>
    Identical = 0,

    /// <summary>The phone does not have the record. The restore adds it.</summary>
    Add = 1,

    /// <summary>The record is different on both sides. The user chooses.</summary>
    Conflict = 2,

    /// <summary>The user deleted the workout on this phone. A deleted workout does not come back.</summary>
    DeletedOnPhone = 3,

    /// <summary>The file has a newer deletion of the workout. The restore deletes the local workout.</summary>
    DeleteLocal = 4,

    /// <summary>Replace mode: the file has other content. The restore writes the content of the file.</summary>
    ReplaceLocal = 5,

    /// <summary>Replace mode: the file does not have the local record. The restore removes it.</summary>
    RemoveLocal = 6,

    /// <summary>The file has the tombstone of a workout that the phone never had. The restore keeps the tombstone.</summary>
    AddTombstone = 7,
}
