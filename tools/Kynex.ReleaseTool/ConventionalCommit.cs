using System;
using System.Text.RegularExpressions;

namespace Kynex.ReleaseTool;

/// <summary>Reads the type and the breaking-change marks of a conventional commit.</summary>
internal static partial class ConventionalCommit
{
    /// <summary>Gets the pattern of a title: type, optional scope, optional "!", ": " and a subject.</summary>
    [GeneratedRegex(@"^(?<type>[a-z]+)(?:\([^)]*\))?(?<breaking>!)?: .+$", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex Header { get; }

    /// <summary>Returns true when the title has "!" or the body has a BREAKING CHANGE footer.</summary>
    /// <param name="commit">The commit.</param>
    /// <returns>True for a breaking change.</returns>
    public static bool IsBreaking(ReleaseCommit commit)
    {
        ArgumentNullException.ThrowIfNull(commit);
        Match header = Header.Match(commit.Title);
        if (header.Success && header.Groups["breaking"].Success)
        {
            return true;
        }

        foreach (string line in commit.Body.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith("BREAKING CHANGE:", StringComparison.Ordinal) || trimmed.StartsWith("BREAKING-CHANGE:", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the type of a conventional title.</summary>
    /// <param name="title">The title.</param>
    /// <returns>The type, for example "feat", or null when the title is not conventional.</returns>
    public static string? Type(string title)
    {
        Match header = Header.Match(title);
        return header.Success ? header.Groups["type"].Value : null;
    }
}
