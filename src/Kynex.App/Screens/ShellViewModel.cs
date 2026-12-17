using System.ComponentModel;
using System.Threading.Tasks;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>The frame of the app: the current screen and the bottom navigation on the top-level screens.</summary>
internal sealed class ShellViewModel : ObservableObject
{
    /// <summary>Initializes a new instance of the <see cref="ShellViewModel"/> class.</summary>
    /// <param name="navigator">The navigation.</param>
    public ShellViewModel(Navigator navigator)
    {
        Navigator = navigator;
        Navigator.PropertyChanged += OnNavigatorChanged;
    }

    /// <summary>Gets the navigation.</summary>
    public Navigator Navigator { get; }

    /// <summary>Gets the screen that shows.</summary>
    public Screen Current => Navigator.Current;

    /// <summary>Gets a value indicating whether the bottom navigation shows. A workout that records has no bottom navigation.</summary>
    public bool IsNavigationVisible => Navigator.Current.IsTopLevel;

    /// <summary>Gets or sets the selected item of the bottom navigation. A change shows that tab.</summary>
    public int SelectedTabIndex
    {
        get => (int)Navigator.SelectedTab;
        set
        {
            if (value != (int)Navigator.SelectedTab && value is >= 0 and <= (int)Tab.Settings)
            {
                Detached.Run(ShowTabAsync((Tab)value));
            }
        }
    }

    /// <summary>Moves the clock values of the current screen. The view calls it once a second.</summary>
    public void Tick()
    {
        Navigator.Current.Tick();
    }

    private async Task ShowTabAsync(Tab tab)
    {
        await Navigator.ShowTabAsync(tab).ConfigureAwait(true);
    }

    private void OnNavigatorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, nameof(Navigator.Current), System.StringComparison.Ordinal))
        {
            OnPropertyChanged(nameof(Current));
            OnPropertyChanged(nameof(IsNavigationVisible));
        }
        else if (string.Equals(e.PropertyName, nameof(Navigator.SelectedTab), System.StringComparison.Ordinal))
        {
            OnPropertyChanged(nameof(SelectedTabIndex));
        }
    }
}
