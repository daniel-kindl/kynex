using System;
using System.Collections.Generic;
using System.Globalization;

namespace Kynex.ReleaseTool;

/// <summary>
/// A strict X.Y.Z release version and its Android version code. The version code is major * 10000 + minor * 100 + patch,
/// so a higher version always has a higher version code. The minor and patch parts are at most 99, and the major part is
/// at most 209999, so that the version code stays below the Android limit of 2100000000.
/// </summary>
internal sealed class AppVersion : IEquatable<AppVersion>
{
    private const int MAX_PART = 99;
    private const int MAX_MAJOR = 209_999;

    private AppVersion(int major, int minor, int patch)
    {
        Major = major;
        Minor = minor;
        Patch = patch;
    }

    /// <summary>Gets the major part.</summary>
    public int Major { get; }

    /// <summary>Gets the minor part.</summary>
    public int Minor { get; }

    /// <summary>Gets the patch part.</summary>
    public int Patch { get; }

    /// <summary>Gets the Android version code: major * 10000 + minor * 100 + patch.</summary>
    public long VersionCode => (Major * 10_000L) + (Minor * 100L) + Patch;

    /// <summary>Reads a strict X.Y.Z version inside the limits of the version code.</summary>
    /// <param name="text">The text, with no "v".</param>
    /// <returns>The version, or null when the text is not a strict version inside the limits.</returns>
    public static AppVersion? Parse(string? text)
    {
        string[] parts = (text ?? string.Empty).Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        int? major = Part(parts[0]);
        int? minor = Part(parts[1]);
        int? patch = Part(parts[2]);
        return major is null || minor is null || patch is null ? null : Create(major.Value, minor.Value, patch.Value);
    }

    /// <summary>Reads the versions of the strict vX.Y.Z tags, and ignores each other tag.</summary>
    /// <param name="tags">The tag names.</param>
    /// <returns>The versions, in the order of the tags.</returns>
    public static List<AppVersion> ReleaseTags(IEnumerable<string> tags)
    {
        ArgumentNullException.ThrowIfNull(tags);
        List<AppVersion> versions = [];
        foreach (string tag in tags)
        {
            AppVersion? version = tag.StartsWith('v', StringComparison.Ordinal) ? Parse(tag[1..]) : null;
            if (version is not null)
            {
                versions.Add(version);
            }
        }

        return versions;
    }

    /// <summary>Returns the next version for an explicit bump.</summary>
    /// <param name="bump">The bump. Auto is not an explicit bump.</param>
    /// <returns>The next version, or null when it is outside the limits of the version code.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The bump is not explicit.</exception>
    public AppVersion? Bump(VersionBump bump)
    {
        return bump switch
        {
            VersionBump.Patch => Create(Major, Minor, Patch + 1),
            VersionBump.Minor => Create(Major, Minor + 1, 0),
            VersionBump.Major => Create(Major + 1, 0, 0),
            VersionBump.Auto => throw new ArgumentOutOfRangeException(nameof(bump), bump, "An explicit bump is required."),
            _ => throw new ArgumentOutOfRangeException(nameof(bump), bump, "The bump is not known."),
        };
    }

    /// <inheritdoc/>
    public bool Equals(AppVersion? other)
    {
        return other is not null && Major == other.Major && Minor == other.Minor && Patch == other.Patch;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return obj is AppVersion other && Equals(other);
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

    private static AppVersion? Create(int major, int minor, int patch)
    {
        return major > MAX_MAJOR || minor > MAX_PART || patch > MAX_PART ? null : new AppVersion(major, minor, patch);
    }

    private static int? Part(string text)
    {
        bool strict = text.Length is > 0 and <= 6
            && (string.Equals(text, "0", StringComparison.Ordinal) || text[0] is >= '1' and <= '9')
            && !text.AsSpan().ContainsAnyExceptInRange('0', '9');
        return strict ? int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture) : null;
    }
}
