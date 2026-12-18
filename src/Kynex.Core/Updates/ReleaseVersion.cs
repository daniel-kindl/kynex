using System;
using System.Globalization;

namespace Kynex.Core.Updates;

/// <summary>
/// A stable release version in strict SemVer: "MAJOR.MINOR.PATCH", with no leading zero, no pre-release and no
/// build metadata. Versions order by number. The release workflow gives each version the Android version code
/// major * 10000 + minor * 100 + patch, so the minor and patch parts are at most 99.
/// </summary>
public sealed class ReleaseVersion : IComparable, IComparable<ReleaseVersion>, IEquatable<ReleaseVersion>
{
    private const int MAX_DIGITS = 9;
    private const int MAX_PART = 99;

    private ReleaseVersion(int major, int minor, int patch)
    {
        Major = major;
        Minor = minor;
        Patch = patch;
    }

    /// <summary>Gets the major number.</summary>
    public int Major { get; }

    /// <summary>Gets the minor number.</summary>
    public int Minor { get; }

    /// <summary>Gets the patch number.</summary>
    public int Patch { get; }

    /// <summary>Gets the Android version code of the release: major * 10000 + minor * 100 + patch.</summary>
    public long VersionCode => (Major * 10000L) + (Minor * 100L) + Patch;

    /// <summary>Gets a value indicating whether the version has a version code: the minor and patch parts are at most 99.</summary>
    public bool HasVersionCode => Minor <= MAX_PART && Patch <= MAX_PART;

    /// <summary>Returns true when the left version is lower than the right version.</summary>
    /// <param name="left">The left version.</param>
    /// <param name="right">The right version.</param>
    /// <returns>True when left is lower.</returns>
    public static bool operator <(ReleaseVersion? left, ReleaseVersion? right)
    {
        return Compare(left, right) < 0;
    }

    /// <summary>Returns true when the left version is higher than the right version.</summary>
    /// <param name="left">The left version.</param>
    /// <param name="right">The right version.</param>
    /// <returns>True when left is higher.</returns>
    public static bool operator >(ReleaseVersion? left, ReleaseVersion? right)
    {
        return Compare(left, right) > 0;
    }

    /// <summary>Returns true when the left version is lower than or equal to the right version.</summary>
    /// <param name="left">The left version.</param>
    /// <param name="right">The right version.</param>
    /// <returns>True when left is lower or equal.</returns>
    public static bool operator <=(ReleaseVersion? left, ReleaseVersion? right)
    {
        return Compare(left, right) <= 0;
    }

    /// <summary>Returns true when the left version is higher than or equal to the right version.</summary>
    /// <param name="left">The left version.</param>
    /// <param name="right">The right version.</param>
    /// <returns>True when left is higher or equal.</returns>
    public static bool operator >=(ReleaseVersion? left, ReleaseVersion? right)
    {
        return Compare(left, right) >= 0;
    }

    /// <summary>Returns true when both versions are equal.</summary>
    /// <param name="left">The left version.</param>
    /// <param name="right">The right version.</param>
    /// <returns>True when equal.</returns>
    public static bool operator ==(ReleaseVersion? left, ReleaseVersion? right)
    {
        return Compare(left, right) == 0;
    }

    /// <summary>Returns true when the versions differ.</summary>
    /// <param name="left">The left version.</param>
    /// <param name="right">The right version.</param>
    /// <returns>True when they differ.</returns>
    public static bool operator !=(ReleaseVersion? left, ReleaseVersion? right)
    {
        return Compare(left, right) != 0;
    }

    /// <summary>Reads a strict stable version.</summary>
    /// <param name="text">The text, for example "1.2.3".</param>
    /// <returns>The version, or null when the text is not a strict stable SemVer version.</returns>
    public static ReleaseVersion? Parse(string? text)
    {
        if (text is null)
        {
            return null;
        }

        string[] parts = text.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        int? major = ParsePart(parts[0]);
        int? minor = ParsePart(parts[1]);
        int? patch = ParsePart(parts[2]);
        return major is null || minor is null || patch is null ? null : new ReleaseVersion(major.Value, minor.Value, patch.Value);
    }

    /// <inheritdoc/>
    public int CompareTo(object? obj)
    {
        return obj is null or ReleaseVersion
            ? CompareTo(obj as ReleaseVersion)
            : throw new ArgumentException("The object is not a release version.", nameof(obj));
    }

    /// <inheritdoc/>
    public int CompareTo(ReleaseVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        int major = Major.CompareTo(other.Major);
        if (major != 0)
        {
            return major;
        }

        int minor = Minor.CompareTo(other.Minor);
        return minor != 0 ? minor : Patch.CompareTo(other.Patch);
    }

    /// <inheritdoc/>
    public bool Equals(ReleaseVersion? other)
    {
        return other is not null && CompareTo(other) == 0;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return Equals(obj as ReleaseVersion);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(Major, Minor, Patch);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}");
    }

    private static int Compare(ReleaseVersion? left, ReleaseVersion? right)
    {
        return left?.CompareTo(right) ?? (right is null ? 0 : -1);
    }

    private static int? ParsePart(string part)
    {
        if (part.Length is 0 or > MAX_DIGITS || (part.Length > 1 && part[0] == '0'))
        {
            return null;
        }

        foreach (char character in part)
        {
            if (!char.IsAsciiDigit(character))
            {
                return null;
            }
        }

        return int.Parse(part, NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
