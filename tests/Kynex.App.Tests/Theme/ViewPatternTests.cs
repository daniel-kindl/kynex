using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Theme;

/// <summary>
/// An input error shows its text next to the warning icon on each screen, never as plain text
/// (issue #127). Each sub-screen title next to a Back button uses the same title style (issue #129).
/// </summary>
public sealed class ViewPatternTests
{
    private const string INPUT_STATUS = "{Binding InputStatus}";
    private const string ALERT_ICON = "{StaticResource IconAlert}";

    [Fact]
    public void EachInputErrorHasTheWarningIcon()
    {
        string[] views = [.. Directory.EnumerateFiles(Path.Combine(RepositoryFiles.AppSource, "Views"), "*.axaml")];
        (string File, XElement Block)[] errors = [.. views.SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo)
            .Descendants()
            .Where(element => string.Equals(element.Name.LocalName, "TextBlock", StringComparison.Ordinal)
                && string.Equals((string?)element.Attribute("Text"), INPUT_STATUS, StringComparison.Ordinal))
            .Select(element => (Path.GetFileName(path), element)))];

        string[] findings = [.. errors
            .Where(entry => !HasWarningIcon(entry.Block))
            .Select(entry => string.Create(CultureInfo.InvariantCulture, $"{entry.File}:{((System.Xml.IXmlLineInfo)entry.Block).LineNumber}"))];

        Assert.NotEmpty(errors);
        Assert.Empty(findings);
    }

    [Fact]
    public void EachSubScreenTitleUsesTheTitleStyle()
    {
        string[] findings = [.. Directory.EnumerateFiles(Path.Combine(RepositoryFiles.AppSource, "Views"), "*.axaml")
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo)
                .Descendants()
                .Where(element => string.Equals(element.Name.LocalName, "Button", StringComparison.Ordinal)
                    && string.Equals((string?)element.Attribute("Command"), "{Binding BackCommand}", StringComparison.Ordinal))
                .SelectMany(back => back.ElementsAfterSelf().Where(element => string.Equals(element.Name.LocalName, "TextBlock", StringComparison.Ordinal)))
                .Where(title => !string.Equals((string?)title.Attribute("Classes"), "title", StringComparison.Ordinal))
                .Select(title => string.Create(CultureInfo.InvariantCulture, $"{Path.GetFileName(path)}:{((System.Xml.IXmlLineInfo)title).LineNumber}")))];

        Assert.Empty(findings);
    }

    /// <summary>Each action that deletes data is red text or a red icon (the owner decision of 2026-12-18).</summary>
    [Fact]
    public void EachDestructiveActionIsRed()
    {
        string[] commands = ["{Binding DiscardCommand}", "{Binding DeleteCommand}", "{Binding RemoveCommand}", "{Binding ForgetCommand}"];
        (string File, XElement Button)[] actions = [.. Directory.EnumerateFiles(Path.Combine(RepositoryFiles.AppSource, "Views"), "*.axaml")
            .SelectMany(path => XDocument.Load(path, LoadOptions.SetLineInfo)
                .Descendants()
                .Where(element => string.Equals(element.Name.LocalName, "Button", StringComparison.Ordinal)
                    && commands.Contains((string?)element.Attribute("Command"), StringComparer.Ordinal))
                .Select(element => (Path.GetFileName(path), element)))];

        string[] findings = [.. actions
            .Where(entry => !((string?)entry.Button.Attribute("Classes") ?? string.Empty).Split(' ').Contains("destructive", StringComparer.Ordinal))
            .Select(entry => string.Create(CultureInfo.InvariantCulture, $"{entry.File}:{((System.Xml.IXmlLineInfo)entry.Button).LineNumber}"))];

        Assert.NotEmpty(actions);
        Assert.Empty(findings);
    }

    /// <summary>Finish is never red. Restore is red only when it replaces data.</summary>
    [Fact]
    public void FinishIsNeverRedAndRestoreIsRedOnlyForReplace()
    {
        XElement[] buttons = [.. Directory.EnumerateFiles(Path.Combine(RepositoryFiles.AppSource, "Views"), "*.axaml")
            .SelectMany(path => XDocument.Load(path).Descendants().Where(element => string.Equals(element.Name.LocalName, "Button", StringComparison.Ordinal)))];
        XElement[] finish = [.. buttons.Where(button => string.Equals((string?)button.Attribute("Command"), "{Binding FinishCommand}", StringComparison.Ordinal))];
        XElement restore = Assert.Single(buttons, button => string.Equals((string?)button.Attribute("Command"), "{Binding Restore.RestoreCommand}", StringComparison.Ordinal));

        Assert.NotEmpty(finish);
        Assert.All(finish, button => Assert.DoesNotContain("destructive", (string?)button.Attribute("Classes") ?? string.Empty, StringComparison.Ordinal));
        Assert.All(finish, button => Assert.DoesNotContain("danger", (string?)button.Attribute("Classes") ?? string.Empty, StringComparison.Ordinal));
        Assert.Equal("{Binding Restore.IsReplace}", (string?)restore.Attribute("Classes.destructive"));
        // Save backup file is the one primary action of the screen, so a merge restore is a confirm button.
        Assert.Equal("{Binding !Restore.IsReplace}", (string?)restore.Attribute("Classes.confirm"));
    }

    private static bool HasWarningIcon(XElement block)
    {
        return block.Parent is { } row
            && string.Equals(row.Name.LocalName, "Grid", StringComparison.Ordinal)
            && row.Elements().Any(element => string.Equals(element.Name.LocalName, "Path", StringComparison.Ordinal)
                && string.Equals((string?)element.Attribute("Data"), ALERT_ICON, StringComparison.Ordinal));
    }
}
