namespace Kynex.Core.Backup;

/// <summary>The choice of the user for a conflict.</summary>
public enum ConflictChoice
{
    /// <summary>Keep the record of the phone.</summary>
    KeepLocal = 0,

    /// <summary>Use the record of the file in place of the record of the phone.</summary>
    UseBackup = 1,

    /// <summary>Keep both: one of the two gets a new identifier. Only for a workout, a routine or an exercise.</summary>
    KeepBoth = 2,
}
