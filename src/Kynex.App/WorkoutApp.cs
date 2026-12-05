using System;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Formatting;
using Kynex.App.Screens;
using Kynex.App.Text;
using Kynex.App.Views;

namespace Kynex.App;

/// <summary>
/// The workout app: its screens, its navigation and its view. The Android host creates one instance, shows
/// <see cref="CreateView"/> and sends the Android back action to <see cref="GoBackAsync"/>.
/// </summary>
public sealed class WorkoutApp
{
    private readonly ShellViewModel _shell;
    private readonly ScreenContext _context;

    /// <summary>Initializes a new instance of the <see cref="WorkoutApp"/> class. The app uses the current culture and the clock's time zone.</summary>
    /// <param name="services">The commands on the store.</param>
    public WorkoutApp(AppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        Navigator navigator = new();
        _context = new ScreenContext(
            services,
            navigator,
            new ValueFormatter(new ResourceTextSource(), CultureInfo.CurrentCulture),
            services.Clock.LocalTimeZone);
        _shell = new ShellViewModel(navigator);
    }

    /// <summary>Shows Home and reads its data.</summary>
    /// <returns>A task that completes when Home has its data.</returns>
    public Task StartAsync()
    {
        return _shell.Navigator.StartAsync(_context);
    }

    /// <summary>Creates the view of the app. Start the app first.</summary>
    /// <returns>The view.</returns>
    public Control CreateView()
    {
        return new ShellView { DataContext = _shell };
    }

    /// <summary>
    /// Handles the Android back action at once: it starts to go back and returns true, or returns false on Home with
    /// nothing open, so that Android leaves the app. Back never ends or discards a workout.
    /// </summary>
    /// <returns>True when the app handles back.</returns>
    public bool HandleBack()
    {
        if (!_shell.Navigator.CanGoBack)
        {
            return false;
        }

        _ = GoBackAsync();
        return true;
    }

    /// <summary>Goes back one step. Back never ends or discards a workout.</summary>
    /// <returns>False on Home, so the host lets Android leave the app.</returns>
    public Task<bool> GoBackAsync()
    {
        return _shell.Navigator.GoBackAsync();
    }
}
