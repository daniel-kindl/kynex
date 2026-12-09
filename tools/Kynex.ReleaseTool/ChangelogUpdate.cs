using System;
using System.Linq;

namespace Kynex.ReleaseTool;

/// <summary>
/// Reads and moves the "## Unreleased" entries of CHANGELOG.md. A release moves them under a new "## X.Y.Z" heading below
/// an empty Unreleased heading. The tool writes "\n" line ends.
/// </summary>
internal static class ChangelogUpdate
{
    private const string UNRELEASED = "## Unreleased";
    private const string SECTION = "## ";

    /// <summary>Returns the entries under the Unreleased heading.</summary>
    /// <param name="changelog">The changelog text.</param>
    /// <returns>The trimmed entries, an empty string when there are none, or null when the heading is missing.</returns>
    public static string? ReadUnreleased(string changelog)
    {
        string[] lines = Lines(changelog);
        int heading = Array.FindIndex(lines, static line => string.Equals(line, UNRELEASED, StringComparison.Ordinal));
        return heading < 0 ? null : Body(lines, heading);
    }

    /// <summary>Moves the entries under a new version heading, and leaves the Unreleased heading empty.</summary>
    /// <param name="changelog">The changelog text. It must have the Unreleased heading.</param>
    /// <param name="version">The new version.</param>
    /// <param name="notes">The entries of the new version.</param>
    /// <returns>The new changelog text.</returns>
    /// <exception cref="ArgumentException">The changelog has no Unreleased heading.</exception>
    public static string Apply(string changelog, AppVersion version, string notes)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(notes);
        string[] lines = Lines(changelog);
        int heading = Array.FindIndex(lines, static line => string.Equals(line, UNRELEASED, StringComparison.Ordinal));
        if (heading < 0)
        {
            throw new ArgumentException("The changelog has no Unreleased heading.", nameof(changelog));
        }

        int next = NextHeading(lines, heading);
        string prefix = string.Join('\n', lines[..(heading + 1)]);
        string suffix = next < lines.Length ? "\n" + string.Join('\n', lines[next..]) : string.Empty;
        return prefix + "\n\n" + SECTION + version + "\n\n" + notes.Trim() + "\n" + suffix;
    }

    /// <summary>Returns the entries of one version.</summary>
    /// <param name="changelog">The changelog text.</param>
    /// <param name="version">The version.</param>
    /// <returns>The trimmed entries, or null when the version has no heading.</returns>
    public static string? ForVersion(string changelog, AppVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        string[] lines = Lines(changelog);
        string expected = SECTION + version;
        int heading = Array.FindIndex(lines, line => string.Equals(line, expected, StringComparison.Ordinal));
        return heading < 0 ? null : Body(lines, heading);
    }

    private static string Body(string[] lines, int heading)
    {
        return string.Join('\n', lines[(heading + 1)..NextHeading(lines, heading)]).Trim();
    }

    private static int NextHeading(string[] lines, int heading)
    {
        int next = lines.Skip(heading + 1).ToList().FindIndex(static line => line.StartsWith(SECTION, StringComparison.Ordinal));
        return next < 0 ? lines.Length : heading + 1 + next;
    }

    private static string[] Lines(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
    }
}
