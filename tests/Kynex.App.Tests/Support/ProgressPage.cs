using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Kynex.App.Tests.Support;

/// <summary>
/// Checks the whole Progress page. Progress builds only the sections on the screen, so each check scrolls each section
/// into view in turn.
/// </summary>
internal static class ProgressPage
{
    /// <summary>Gives the one visible control with the name, in any section.</summary>
    /// <typeparam name="T">The type of the control.</typeparam>
    /// <param name="root">The window.</param>
    /// <param name="name">The name of the control.</param>
    /// <returns>The control.</returns>
    /// <exception cref="Xunit.Sdk.XunitException">No section has the control.</exception>
    public static T Find<T>(Visual root, string name)
        where T : Control
    {
        foreach (int _ in EachSection(root))
        {
            if (UiTree.Has<T>(root, name))
            {
                return UiTree.Find<T>(root, name);
            }
        }

        throw new Xunit.Sdk.XunitException($"No section has a visible {typeof(T).Name} named \"{name}\".");
    }

    /// <summary>Tells if a visible control of a section matches.</summary>
    /// <typeparam name="T">The type of the control.</typeparam>
    /// <param name="root">The window.</param>
    /// <param name="match">The condition.</param>
    /// <returns>True when a control matches.</returns>
    public static bool Any<T>(Visual root, Func<T, bool> match)
        where T : Control
    {
        return EachSection(root).Any(_ => UiTree.All<T>(root).Any(match));
    }

    /// <summary>Runs an audit with each section on the screen, and gives each different finding once.</summary>
    /// <param name="root">The window.</param>
    /// <param name="audit">The audit.</param>
    /// <returns>The findings.</returns>
    public static IReadOnlyList<string> Audit(Visual root, Func<Visual, IReadOnlyList<string>> audit)
    {
        ArgumentNullException.ThrowIfNull(audit);
        List<string> findings = [];
        foreach (int _ in EachSection(root))
        {
            findings.AddRange(audit(root).Where(finding => !findings.Contains(finding, StringComparer.Ordinal)));
        }

        return findings;
    }

    /// <summary>Scrolls one section into view, such as the strength section with the text at 200%.</summary>
    /// <param name="root">The window.</param>
    /// <param name="index">The index of the section in the list of sections.</param>
    public static void ShowSection(Visual root, int index)
    {
        UiTree.All<ItemsControl>(root).Single(static list => string.Equals(list.Name, "Sections", StringComparison.Ordinal)).ScrollIntoView(index);
        UiTree.Settle();
    }

    /// <summary>Scrolls each section into view in turn, from the top, and then back to the top.</summary>
    /// <param name="root">The window.</param>
    /// <returns>The index of the section on the screen.</returns>
    private static IEnumerable<int> EachSection(Visual root)
    {
        ItemsControl sections = UiTree.All<ItemsControl>(root).Single(static list => string.Equals(list.Name, "Sections", StringComparison.Ordinal));
        try
        {
            for (int index = 0; index < sections.ItemCount; index++)
            {
                sections.ScrollIntoView(index);
                UiTree.Settle();
                yield return index;
            }
        }
        finally
        {
            // Back to the top of the page, with its padding, as when the screen opens.
            sections.FindAncestorOfType<ScrollViewer>()?.ScrollToHome();
            UiTree.Settle();
        }
    }
}
