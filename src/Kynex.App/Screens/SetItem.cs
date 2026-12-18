using System;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>
/// A recorded set of the selected activity. In the active workout, a tap opens it in place with the inputs of the screen's
/// set editor, and only one set is open at a time. The correction of a finished workout uses the same item.
/// </summary>
/// <param name="setId">The set.</param>
/// <param name="number">The position of the set, as text, such as "Set 2".</param>
/// <param name="values">The values, such as "100 kg × 5".</param>
/// <param name="editName">The accessible name of the correct action.</param>
/// <param name="removeName">The accessible name of the remove action.</param>
/// <param name="editCommand">Loads the set into the inputs to correct it, or in the active workout opens the set in place or closes it.</param>
/// <param name="removeCommand">Asks to remove the set.</param>
internal sealed class SetItem(Guid setId, string number, string values, string editName, string removeName, AsyncCommand editCommand, AsyncCommand removeCommand) : ObservableObject
{
    /// <summary>Gets the set.</summary>
    public Guid SetId { get; } = setId;

    /// <summary>Gets the position of the set, as text, such as "Set 2".</summary>
    public string Number { get; } = number;

    /// <summary>Gets the values, such as "100 kg × 5".</summary>
    public string Values { get; } = values;

    /// <summary>Gets the accessible name of the correct action.</summary>
    public string EditName { get; } = editName;

    /// <summary>Gets the accessible name of the remove action.</summary>
    public string RemoveName { get; } = removeName;

    /// <summary>Gets the command that loads the set into the inputs, or opens or closes it in place.</summary>
    public AsyncCommand EditCommand { get; } = editCommand;

    /// <summary>Gets the command that asks to remove the set.</summary>
    public AsyncCommand RemoveCommand { get; } = removeCommand;

    /// <summary>Gets a value indicating whether the set is open in place.</summary>
    public bool IsOpen
    {
        get;
        set => SetProperty(ref field, value);
    }

    /// <summary>Gets the inputs of the set while it is open. They belong to the screen, so a reload keeps the typed values.</summary>
    public SetEntry? Editor { get; init; }

    /// <summary>Gets the accessible name of the header of the open set, which closes it, such as "Close Set 2".</summary>
    public string CloseName { get; init; } = string.Empty;

    /// <summary>Gets the text of the save action of an open set, such as "Save set 2".</summary>
    public string SaveLabel { get; init; } = string.Empty;

    /// <summary>Gets the command that writes the typed values as a correction of the open set.</summary>
    public AsyncCommand? SaveCommand { get; init; }
}
