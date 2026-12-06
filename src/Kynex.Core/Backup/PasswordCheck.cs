namespace Kynex.Core.Backup;

/// <summary>The result of the check of a new backup password.</summary>
public enum PasswordCheck
{
    /// <summary>The password is long enough, and the two entries are the same.</summary>
    Valid = 0,

    /// <summary>The password has fewer characters than the minimum.</summary>
    TooShort = 1,

    /// <summary>The two entries are not the same.</summary>
    Different = 2,
}
