using System;
using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A metric that a trend page can show. One is selected at a time.</summary>
/// <param name="name">The shown name.</param>
/// <param name="select">Selects the metric on the page.</param>
internal sealed class MetricChoice(string name, Func<Task> select) : ObservableObject
{
    /// <summary>Gets the shown name.</summary>
    public string Name { get; } = name;

    /// <summary>Gets a value indicating whether the page shows the metric.</summary>
    public bool IsSelected { get; private set; }

    /// <summary>Gets the command that shows the metric.</summary>
    public AsyncCommand SelectCommand { get; } = new(select);

    /// <summary>Tells the choice whether the page shows its metric.</summary>
    /// <param name="isSelected">True when the page shows it.</param>
    public void Update(bool isSelected)
    {
        IsSelected = isSelected;

        // A tap on the chosen button toggles it on screen, so the property says its state again, also when it is the same.
        OnPropertyChanged(nameof(IsSelected));
    }
}
