using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Theme;

/// <summary>AC-055: only the token file defines colors. Each other file refers to a token.</summary>
public sealed partial class TokenAuditTests
{
    private const string TOKEN_FILE = "Tokens.axaml";

    [Fact]
    public void NoMarkupFileOutsideTheTokensHasAColorLiteral()
    {
        string[] findings = [.. Directory.EnumerateFiles(RepositoryFiles.AppSource, "*.axaml", SearchOption.AllDirectories)
            .Where(path => !string.Equals(Path.GetFileName(path), TOKEN_FILE, System.StringComparison.Ordinal) && !IsBuildOutput(path))
            .SelectMany(path => File.ReadLines(path)
                .Select((line, index) => (line, index))
                .Where(entry => HexColor.IsMatch(entry.line) || NamedColor.IsMatch(entry.line))
                .Select(entry => string.Create(CultureInfo.InvariantCulture, $"{Path.GetFileName(path)}:{entry.index + 1}: {entry.line.Trim()}")))];

        Assert.Empty(findings);
    }

    [Fact]
    public void NoCodeFileCreatesAColor()
    {
        string[] findings = [.. Directory.EnumerateFiles(RepositoryFiles.AppSource, "*.cs", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path))
            .SelectMany(path => File.ReadLines(path)
                .Select((line, index) => (line, index))
                .Where(entry => CodeColor.IsMatch(entry.line))
                .Select(entry => string.Create(CultureInfo.InvariantCulture, $"{Path.GetFileName(path)}:{entry.index + 1}: {entry.line.Trim()}")))];

        Assert.Empty(findings);
    }

    [Fact]
    public void TheTokenFileExists()
    {
        Assert.True(File.Exists(Path.Combine(RepositoryFiles.AppSource, "Theme", TOKEN_FILE)));
    }

    private static bool IsBuildOutput(string path)
    {
        string relative = Path.GetRelativePath(RepositoryFiles.AppSource, path);
        return relative.StartsWith("bin", System.StringComparison.Ordinal) || relative.StartsWith("obj", System.StringComparison.Ordinal);
    }

    [GeneratedRegex("\"#[0-9A-Fa-f]{3,8}\"", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HexColor { get; }

    [GeneratedRegex("(?:Background|Foreground|BorderBrush|Fill|Stroke|Color)=\"[A-Za-z]+\"", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NamedColor { get; }

    [GeneratedRegex(@"\b(?:Colors|Brushes)\.[A-Z]|Color\.(?:Parse|FromRgb|FromArgb|FromUInt32)\(", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CodeColor { get; }
}
