using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>One choice of a group of radio buttons on Progress, such as a period or an exercise.</summary>
/// <param name="group">The radio button group of the choice. Each group of choices on the screen has its own name.</param>
/// <param name="label">The text and the accessible name of the choice.</param>
/// <param name="select">Selects the choice.</param>
internal sealed class ProgressChoice(string group, string label, Func<Task> select) : ObservableObject
{
    /// <summary>Gets the radio button group of the choice.</summary>
    public string Group { get; } = group;

    /// <summary>Gets the text and the accessible name of the choice.</summary>
    public string Label { get; } = label;

    /// <summary>Gets or sets a value indicating whether the choice is selected.</summary>
    public bool IsSelected
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Gets the value that the choice selects, such as an exercise. Two choices with the same key are the same choice.</summary>
    public object? Key { get; init; }

    /// <summary>
    /// Gets the command that selects the choice. The choice stays enabled while its read runs, so it keeps the focus. The
    /// screen shows only the newest read.
    /// </summary>
    public AsyncCommand SelectCommand { get; } = new(select, blocksWhileRunning: false);

    /// <summary>
    /// Shows new choices in a list. A choice with the same key as a shown choice keeps the shown choice and takes its new
    /// selection. So the control of a shown choice stays, and keeps the keyboard focus and the place of a screen reader
    /// (AC-060).
    /// </summary>
    /// <param name="shown">The shown choices.</param>
    /// <param name="choices">The new choices, in the order to show.</param>
    /// <returns>The choices that were not shown before, in the order of the list.</returns>
    public static IReadOnlyList<ProgressChoice> Update(ObservableCollection<ProgressChoice> shown, IReadOnlyList<ProgressChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(choices);
        HashSet<object?> keys = [.. Keys(choices)];
        for (int index = shown.Count - 1; index >= 0; index--)
        {
            if (!keys.Contains(shown[index].Key))
            {
                shown.RemoveAt(index);
            }
        }

        List<ProgressChoice> added = [];
        for (int index = 0; index < choices.Count; index++)
        {
            ProgressChoice choice = choices[index];
            int at = IndexOf(shown, choice.Key, index);
            if (at < 0)
            {
                shown.Insert(index, choice);
                added.Add(choice);
                continue;
            }

            if (at != index)
            {
                shown.Move(at, index);
            }

            shown[index].IsSelected = choice.IsSelected;
        }

        return added;
    }

    private static IEnumerable<object?> Keys(IReadOnlyList<ProgressChoice> choices)
    {
        foreach (ProgressChoice choice in choices)
        {
            yield return choice.Key;
        }
    }

    private static int IndexOf(ObservableCollection<ProgressChoice> shown, object? key, int start)
    {
        for (int index = start; index < shown.Count; index++)
        {
            if (Equals(shown[index].Key, key))
            {
                return index;
            }
        }

        return -1;
    }
}
