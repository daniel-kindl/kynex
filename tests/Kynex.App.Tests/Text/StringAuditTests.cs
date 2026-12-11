using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Kynex.App.Tests.Support;
using Kynex.App.Text;
using Xunit;

namespace Kynex.App.Tests.Text;

/// <summary>
/// AC-040: no visible English literal in a view. Each text key that code reads is a string resource.
/// The theme files hold only tokens and geometry, and the string file holds the text, so the audit skips them.
/// </summary>
public sealed partial class StringAuditTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void NoViewHasALiteralVisibleText()
    {
        string[] findings = [.. ViewFiles()
            .SelectMany(path => File.ReadLines(path)
                .Select((line, index) => (line, index))
                .Where(entry => LiteralText.IsMatch(entry.line))
                .Select(entry => string.Create(CultureInfo.InvariantCulture, $"{Path.GetFileName(path)}:{entry.index + 1}: {entry.line.Trim()}")))];

        Assert.Empty(findings);
    }

    [Fact]
    public void NoViewHasTextBetweenTags()
    {
        string[] findings = [.. ViewFiles()
            .SelectMany(path => XDocument.Load(path).Descendants()
                .Where(static element => !element.HasElements && !string.IsNullOrWhiteSpace(element.Value) && element.Name.Namespace != Xaml && element.Name.LocalName is not "StreamGeometry")
                .Select(element => $"{Path.GetFileName(path)}: <{element.Name.LocalName}>{element.Value.Trim()}"))];

        Assert.Empty(findings);
    }

    [Fact]
    public void EachCountBeforeAPluralNounHasAFormForOne()
    {
        string[] keys = [.. XDocument.Load(Path.Combine(RepositoryFiles.AppSource, "Text", "Strings.axaml"))
            .Descendants(Xaml + "String")
            .Select(static element => (string)element.Attribute(Xaml + "Key")!)];
        string[] findings = [.. XDocument.Load(Path.Combine(RepositoryFiles.AppSource, "Text", "Strings.axaml"))
            .Descendants(Xaml + "String")
            .Where(static element => CountBeforePlural.IsMatch(element.Value))
            .Select(static element => (string)element.Attribute(Xaml + "Key")!)
            .Where(key => !keys.Contains(key + "One", StringComparer.Ordinal))];

        Assert.Empty(findings);
    }

    [Fact]
    public void EachTextKeyIsAStringResource()
    {
        string[] keys = [.. XDocument.Load(Path.Combine(RepositoryFiles.AppSource, "Text", "Strings.axaml"))
            .Descendants(Xaml + "String")
            .Select(static element => (string)element.Attribute(Xaml + "Key")!)];
        string[] missing = [.. typeof(TextKey).GetFields(BindingFlags.Static | BindingFlags.NonPublic)
            .Select(static field => (string)field.GetRawConstantValue()!)
            .Where(key => !keys.Contains(key, StringComparer.Ordinal))];

        Assert.Empty(missing);
    }

    private static string[] ViewFiles()
    {
        return [.. Directory.EnumerateFiles(RepositoryFiles.AppSource, "*.axaml", SearchOption.AllDirectories)
            .Where(static path => !Path.GetRelativePath(RepositoryFiles.AppSource, path).StartsWith("Text", StringComparison.Ordinal)
                && !Path.GetRelativePath(RepositoryFiles.AppSource, path).StartsWith("Theme", StringComparison.Ordinal)
                && !Path.GetRelativePath(RepositoryFiles.AppSource, path).StartsWith("obj", StringComparison.Ordinal)
                && !Path.GetRelativePath(RepositoryFiles.AppSource, path).StartsWith("bin", StringComparison.Ordinal))];
    }

    /// <summary>A visible text property with a value that is not a binding or a resource.</summary>
    [GeneratedRegex(@"\b(?:Text|Content|Watermark|PlaceholderText|Header|ToolTip\.Tip|AutomationProperties\.Name|AutomationProperties\.HelpText)=""(?!\{)[^""]+""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LiteralText { get; }

    /// <summary>
    /// A count of 1 would read "1 workouts" or "1 reps" (issues #128 and #134). Use a label form, such as "Workouts: {0}",
    /// or add the key with the suffix "One" for a count of 1, such as SetRepsOne.
    /// </summary>
    [GeneratedRegex(@"\{\d+\} (?:workouts|sets|exercises|routines|reps)\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CountBeforePlural { get; }
}
