using System;
using System.Globalization;
using System.Text;

namespace Kynex.Core.Backup;

/// <summary>The rules for a new backup password. Kynex never stores the password, so a lost password cannot be recovered.</summary>
public static class BackupPassword
{
    /// <summary>Gets the minimum number of characters of a new password.</summary>
    public static int MinimumLength => 8;

    /// <summary>Checks a new password and its second entry.</summary>
    /// <param name="password">The password.</param>
    /// <param name="repeat">The second entry of the password.</param>
    /// <returns>The result of the check.</returns>
    public static PasswordCheck Check(string password, string repeat)
    {
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(repeat);
        string normalized = password.Normalize(NormalizationForm.FormC);
        bool isLong = new StringInfo(normalized).LengthInTextElements >= MinimumLength;
        bool isSame = string.Equals(normalized, repeat.Normalize(NormalizationForm.FormC), StringComparison.Ordinal);
        return (isLong, isSame) switch
        {
            (false, _) => PasswordCheck.TooShort,
            (true, false) => PasswordCheck.Different,
            (true, true) => PasswordCheck.Valid,
        };
    }
}
