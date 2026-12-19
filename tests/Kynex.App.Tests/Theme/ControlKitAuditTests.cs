using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Theme;

/// <summary>
/// The control kit of DESIGN.md: each kind of control has one look on every screen. These checks read the views, so a
/// new screen cannot bring back a second look for a stepper, a delete, a cancel or a choice.
/// </summary>
public sealed class ControlKitAuditTests
{
    private static readonly XNamespace Avalonia = "https://github.com/avaloniaui";

    [Fact]
    public void EachStepperIsInACapsule()
    {
        string[] findings = [.. Buttons()
            .Where(static button => HasClass(button.Element, "stepper") && !button.Element.Ancestors(Avalonia + "Border").Any(static border => HasClass(border, "capsule")))
            .Select(static button => button.Where)];

        Assert.Empty(findings);
    }

    [Fact]
    public void NoDeleteIsTextOnly()
    {
        string[] findings = [.. Buttons()
            .Where(static button => HasClass(button.Element, "destructive") && HasClass(button.Element, "quiet"))
            .Select(static button => button.Where)];

        Assert.Empty(findings);
    }

    [Fact]
    public void ADeleteWithTextHasTheTrashIcon()
    {
        string[] findings = [.. Buttons()
            .Where(static button => HasClass(button.Element, "destructive") && !HasClass(button.Element, "icon") && !button.Element.Descendants(Avalonia + "Path").Any(static path => ((string?)path.Attribute("Data"))?.Contains("IconDelete", StringComparison.Ordinal) == true))
            .Select(static button => button.Where)];

        Assert.Empty(findings);
    }

    [Fact]
    public void EachCancelIsQuietText()
    {
        string[] findings = [.. Buttons()
            .Where(static button => IsCancel(button.Element) && !HasClass(button.Element, "quiet") && !HasClass(button.Element, "row"))
            .Select(static button => button.Where)];

        Assert.Empty(findings);
    }

    [Fact]
    public void EachOneOfFewChoiceUsesTheChoiceStyle()
    {
        string[] findings = [.. ViewFiles()
            .SelectMany(static path => XDocument.Load(path).Descendants(Avalonia + "ToggleButton")
                .Where(static toggle => HasClass(toggle, "pill"))
                .Select(toggle => Path.GetFileName(path) + ": " + (string?)toggle.Attribute("Command")))];

        Assert.Empty(findings);
    }

    [Fact]
    public void TheSensorEntryHasTheHeartIconEverywhere()
    {
        string[] findings = [.. Buttons()
            .Where(static button => ((string?)button.Element.Attribute("Command"))?.Contains("OpenSensorsCommand", StringComparison.Ordinal) == true && button.Element.Descendants(Avalonia + "Path").Any(static path => ((string?)path.Attribute("Data"))?.Contains("IconSettings", StringComparison.Ordinal) == true))
            .Select(static button => button.Where)];

        Assert.Empty(findings);
    }

    [Fact]
    public void EachCapsuleOutsideAWorkoutIsCompact()
    {
        string[] workout = ["ActiveWorkoutView.axaml", "SetEntryView.axaml"];
        string[] findings = [.. ViewFiles()
            .Where(path => !workout.Contains(Path.GetFileName(path), StringComparer.Ordinal))
            .SelectMany(static path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants()
                .Where(static element => ((element.Name == Avalonia + "Border" && HasClass(element, "capsule")) || string.Equals(element.Name.LocalName, "SetEntryView", StringComparison.Ordinal))
                    && !HasClass(element, "compact"))
                .Select(element => Path.GetFileName(path) + ":" + ((System.Xml.IXmlLineInfo)element).LineNumber.ToString(System.Globalization.CultureInfo.InvariantCulture)))];

        Assert.Empty(findings);
    }

    [Fact]
    public void AnExerciseRowMovesAndRemovesOnlyFromItsMenu()
    {
        string[] actions = ["MoveUpCommand", "MoveDownCommand", "RemoveCommand"];
        string[] findings = [.. Buttons()
            .Where(button => button.Element.Ancestors(Avalonia + "Border").Any(static border => HasClass(border, "activity"))
                && actions.Any(action => ((string?)button.Element.Attribute("Command"))?.Contains(action, StringComparison.Ordinal) == true)
                && !button.Element.Ancestors().Any(static parent => ((string?)parent.Attribute("IsVisible"))?.Contains("IsActionsOpen", StringComparison.Ordinal) == true))
            .Select(static button => button.Where)];

        Assert.Empty(findings);
    }

    private static bool IsCancel(XElement button)
    {
        string command = (string?)button.Attribute("Command") ?? string.Empty;
        string content = (string?)button.Attribute("Content") ?? string.Empty;
        return !HasClass(button, "primary")
            && (command.Contains("CancelCommand", StringComparison.Ordinal) || command.Contains("CancelTargetCommand", StringComparison.Ordinal)
                || command.Contains("CancelEditCommand", StringComparison.Ordinal) || content.Contains("{StaticResource Cancel", StringComparison.Ordinal));
    }

    private static bool HasClass(XElement element, string name)
    {
        return ((string?)element.Attribute("Classes"))?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(name, StringComparer.Ordinal) == true;
    }

    private static IEnumerable<(XElement Element, string Where)> Buttons()
    {
        return ViewFiles().SelectMany(static path => XDocument.Load(path, LoadOptions.SetLineInfo).Descendants(Avalonia + "Button")
            .Select(button => (button, Path.GetFileName(path) + ":" + ((System.Xml.IXmlLineInfo)button).LineNumber.ToString(System.Globalization.CultureInfo.InvariantCulture))));
    }

    private static IEnumerable<string> ViewFiles()
    {
        return Directory.EnumerateFiles(Path.Combine(RepositoryFiles.AppSource, "Views"), "*.axaml");
    }
}
