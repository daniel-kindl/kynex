using System.Collections.Generic;

namespace Kynex.Core.Training;

/// <summary>Moves an item in an ordered list. The other items keep their order.</summary>
internal static class OrderedItems
{
    /// <summary>Moves the item at one index to a new position.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The ordered items.</param>
    /// <param name="index">The index of the item.</param>
    /// <param name="position">The new position. It must be inside the list.</param>
    public static void Move<T>(List<T> items, int index, int position)
    {
        T item = items[index];
        items.RemoveAt(index);
        items.Insert(position, item);
    }

    /// <summary>Tells whether a position is inside a list.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The ordered items.</param>
    /// <param name="position">The position.</param>
    /// <returns>True when the position is inside the list.</returns>
    public static bool Contains<T>(List<T> items, int position)
    {
        return position >= 0 && position < items.Count;
    }
}
