using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace Kynex.App.Tests.Support;

/// <summary>Checks the touch targets and the accessible names of a rendered screen.</summary>
internal static class TargetAudit
{
    /// <summary>
    /// Each visible control that takes input is at least 48 x 48 dp and has an accessible name.
    /// </summary>
    /// <param name="root">The window or the control to audit.</param>
    /// <returns>One finding per control that fails.</returns>
    public static IReadOnlyList<string> Run(Visual root)
    {
        List<string> findings = [];
        foreach (Control control in root.GetVisualDescendants().OfType<Control>().Where(IsTarget))
        {
            string name = UiTree.NameOf(control) ?? (control is ContentControl { Content: Control content } ? UiTree.All<TextBlock>(content).Select(static block => block.Text).FirstOrDefault() : null) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name) && control is not TextBox)
            {
                findings.Add($"{control.GetType().Name} has no accessible name.");
            }

            // Avalonia.Android gives an edit box its name from the labelled-by relation or from the placeholder only.
            if (control is TextBox box && AutomationProperties.GetLabeledBy(box) is not TextBlock { Text.Length: > 0 } && string.IsNullOrWhiteSpace(box.PlaceholderText))
            {
                findings.Add($"TextBox \"{name}\" has no visible label (LabeledBy) and no placeholder.");
            }

            if (control.Bounds.Width < 48 || control.Bounds.Height < 48)
            {
                findings.Add(string.Create(CultureInfo.InvariantCulture, $"{control.GetType().Name} \"{name}\" is {control.Bounds.Width:F0} x {control.Bounds.Height:F0} dp."));
            }
        }

        return findings;
    }

    /// <summary>
    /// WCAG 2.5.3: the accessible name of each visible button contains its visible label, so a voice command that says
    /// the label reaches the button. The label is the text content, or the first text inside the button.
    /// </summary>
    /// <param name="root">The window or the control to check.</param>
    /// <returns>One finding per button whose name does not contain its label.</returns>
    public static IReadOnlyList<string> LabelsNotInName(Visual root)
    {
        List<string> findings = [];
        foreach (Button button in UiTree.All<Button>(root))
        {
            string? name = UiTree.NameOf(button);
            string? label = button.Content switch
            {
                string text => text,
                Control content => UiTree.All<TextBlock>(content).Select(static block => block.Text).FirstOrDefault(),
                _ => null,
            };
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(label) && !name.Contains(label, StringComparison.OrdinalIgnoreCase))
            {
                findings.Add($"Button \"{name}\" does not contain its label \"{label}\".");
            }
        }

        return findings;
    }

    /// <summary>Finds each visible text that is wider than its box, so part of it is cut off.</summary>
    /// <param name="root">The window or the control to check.</param>
    /// <returns>One finding per text that is cut off.</returns>
    public static IReadOnlyList<string> ClippedText(Visual root)
    {
        // A text can fit its own bounds and still end past the window, when a panel gives it more width than the
        // window has, as a horizontal StackPanel does.
        return [.. UiTree.All<TextBlock>(root)
            .Where(block => block.TextLayout.Width > block.Bounds.Width + 0.5 || EndsPastTheWindow(block, root))
            .Select(static block => string.Create(CultureInfo.InvariantCulture, $"\"{block.Text}\" needs {block.TextLayout.Width:F0} dp and has {block.Bounds.Width:F0} dp."))];
    }

    private static bool EndsPastTheWindow(TextBlock block, Visual root)
    {
        return block.IsEffectivelyVisible
            && block.TranslatePoint(new Point(Math.Min(block.Bounds.Width, block.TextLayout.Width), 0), root) is { } end
            && end.X > root.Bounds.Width + 0.5;
    }

    private static bool IsTarget(Control control)
    {
        return control.IsEffectivelyVisible
            && control is Button or ToggleButton or TabStripItem or TextBox or RadioButton
            && control.FindAncestorOfType<ScrollBar>() is null
            && control.TemplatedParent is not TextBox and not ScrollBar and not ScrollViewer;
    }
}
