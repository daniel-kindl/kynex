using System;
using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A choice in a row, such as a metric of a trend page or the calendar of History. One is selected at a time.</summary>
/// <param name="name">The shown name.</param>
/// <param name="select">Shows the choice on the page.</param>
internal sealed class ViewChoice(string name, Func<Task> select) : ObservableObject
{
    /// <summary>Gets the shown name.</summary>
    public string Name { get; } = name;

    /// <summary>Gets a value indicating whether the page shows the choice.</summary>
    public bool IsSelected { get; private set; }

    /// <summary>Gets the command that shows the choice.</summary>
    public AsyncCommand SelectCommand { get; } = new(select);

    /// <summary>Tells the choice whether the page shows it.</summary>
    /// <param name="isSelected">True when the page shows it.</param>
    public void Update(bool isSelected)
    {
        IsSelected = isSelected;

        // A tap on the chosen button toggles it on screen, so the property says its state again, also when it is the same.
        OnPropertyChanged(nameof(IsSelected));
    }
}
