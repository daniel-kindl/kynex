using System.ComponentModel;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.Core.Updates;

namespace Kynex.App.Screens;

/// <summary>
/// The frame of the app: the current screen and the bottom navigation on the top-level screens. The Settings item shows a
/// dot while an update is offered (R20).
/// </summary>
internal sealed class ShellViewModel : ObservableObject
{
    private readonly Updater? _updater;

    /// <summary>Initializes a new instance of the <see cref="ShellViewModel"/> class.</summary>
    /// <param name="navigator">The navigation.</param>
    /// <param name="updater">The updater of the process, or null when the host has none.</param>
    public ShellViewModel(Navigator navigator, Updater? updater = null)
    {
        Navigator = navigator;
        _updater = updater;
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

    /// <summary>Gets a value indicating whether an update is offered, so the Settings item shows a dot.</summary>
    public bool HasUpdate
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Moves the clock values of the current screen and reads the update status. The view calls it once a second.</summary>
    public void Tick()
    {
        HasUpdate = _updater?.Status.HasOffer == true;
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
