using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Kynex.App.Views;

/// <summary>
/// Lets Tab and Shift+Tab reach each item of a list that builds only the items on the screen, in the order of the items
/// (AC-060). Without it, Tab stops at the built items, and their order can differ from the order of the items after a
/// scroll. Inside one item, Tab works as usual. Between two items, the next item with a control that takes focus scrolls
/// into view and gets the focus. After the last item, the focus leaves the list. Tab from before the list enters at the
/// first item, and Shift+Tab from after the list enters at the last item.
/// </summary>
internal static class VirtualTabNavigation
{
    /// <summary>Lets Tab reach each item of the list.</summary>
    /// <param name="list">A list with a panel that builds only the items on the screen.</param>
    public static void Attach(ItemsControl list)
    {
        ArgumentNullException.ThrowIfNull(list);
        list.AddHandler(InputElement.KeyDownEvent, (_, e) => OnKeyDown(list, e), RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.GotFocusEvent, (_, e) => OnGotFocus(list, e), RoutingStrategies.Bubble);
    }

    private static void OnKeyDown(ItemsControl list, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Tab || (e.KeyModifiers & ~KeyModifiers.Shift) != KeyModifiers.None || e.Source is not InputElement focused)
        {
            return;
        }

        bool back = e.KeyModifiers == KeyModifiers.Shift;
        int index = IndexOf(list, focused);
        if (index < 0 || list.ContainerFromIndex(index) is not { } container)
        {
            return;
        }

        // Inside an item, Tab works as usual. Only the first control of an item for Shift+Tab, or its last control for
        // Tab, moves to another item or out of the list.
        List<InputElement> stops = [.. container.GetVisualDescendants().OfType<InputElement>().Where(IsTabStop)];
        if (stops.Count > 0 && !ReferenceEquals(back ? stops[0] : stops[^1], focused))
        {
            return;
        }

        e.Handled = FocusItem(list, index, back ? -1 : 1) || FocusOutside(list, back);
    }

    /// <summary>The focus enters the list from outside. It goes to the first item, or to the last item for Shift+Tab.</summary>
    /// <param name="list">The list.</param>
    /// <param name="e">The focus change.</param>
    private static void OnGotFocus(ItemsControl list, FocusChangedEventArgs e)
    {
        if (e.NavigationMethod != NavigationMethod.Tab || e.OldFocusedElement is not Visual old || list.IsVisualAncestorOf(old))
        {
            return;
        }

        bool back = e.KeyModifiers == KeyModifiers.Shift;
        _ = FocusItem(list, back ? list.ItemCount : -1, back ? -1 : 1);
    }

    /// <summary>Focuses the first control of the next item, or the last control of the item before, that has one.</summary>
    /// <param name="list">The list.</param>
    /// <param name="index">The index of the item to start from. It does not get the focus.</param>
    /// <param name="step">1 for the next items, -1 for the items before.</param>
    /// <returns>True when a control has the focus.</returns>
    private static bool FocusItem(ItemsControl list, int index, int step)
    {
        for (int item = index + step; item >= 0 && item < list.ItemCount; item += step)
        {
            list.ScrollIntoView(item);
            list.UpdateLayout();
            if (list.ContainerFromIndex(item) is not { } container)
            {
                continue;
            }

            IEnumerable<InputElement> stops = container.GetVisualDescendants().OfType<InputElement>().Where(IsTabStop);
            if ((step > 0 ? stops.FirstOrDefault() : stops.LastOrDefault()) is { } target)
            {
                return ReferenceEquals(TopLevel.GetTopLevel(list)?.FocusManager?.GetFocusedElement(), target)
                    || target.Focus(NavigationMethod.Tab, step > 0 ? KeyModifiers.None : KeyModifiers.Shift);
            }
        }

        return false;
    }

    /// <summary>
    /// Focuses the first control after the list, or the last control before it, in the order of the visual tree. Past the
    /// end of the window, the search goes on from the other end.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="back">True for the control before the list.</param>
    /// <returns>True when a control has the focus.</returns>
    private static bool FocusOutside(ItemsControl list, bool back)
    {
        if (TopLevel.GetTopLevel(list) is not { } top)
        {
            return false;
        }

        List<Visual> all = [.. top.GetVisualDescendants()];
        int start = all.IndexOf(list);
        int end = start + list.GetVisualDescendants().Count();
        IEnumerable<InputElement> before = all.Take(start).OfType<InputElement>().Where(IsTabStop);
        IEnumerable<InputElement> after = all.Skip(end + 1).OfType<InputElement>().Where(IsTabStop);
        InputElement? target = back ? before.LastOrDefault() ?? after.LastOrDefault() : after.FirstOrDefault() ?? before.FirstOrDefault();
        return target is null
            ? FocusItem(list, back ? list.ItemCount : -1, back ? -1 : 1)
            : target.Focus(NavigationMethod.Tab, back ? KeyModifiers.Shift : KeyModifiers.None);
    }

    private static bool IsTabStop(InputElement element)
    {
        return element.Focusable && element.IsTabStop && element.IsEffectivelyVisible && element.IsEffectivelyEnabled;
    }

    private static int IndexOf(ItemsControl list, InputElement element)
    {
        Control? container = element.GetSelfAndVisualAncestors().OfType<Control>().FirstOrDefault(control => ReferenceEquals(control.GetVisualParent(), list.ItemsPanelRoot));
        return container is null ? -1 : list.IndexFromContainer(container);
    }
}
