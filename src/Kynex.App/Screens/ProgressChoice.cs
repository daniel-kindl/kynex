using System;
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

    /// <summary>Gets the command that selects the choice.</summary>
    public AsyncCommand SelectCommand { get; } = new(select);
}
