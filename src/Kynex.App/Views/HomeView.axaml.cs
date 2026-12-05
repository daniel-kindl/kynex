using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Kynex.App.Screens;

namespace Kynex.App.Views;

/// <summary>Home. The code sends a unit choice to the view model.</summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "UserControl brings 11 levels from Avalonia. The view adds no level of its own.")]
public sealed partial class HomeView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="HomeView"/> class.</summary>
    public HomeView()
    {
        InitializeComponent();
    }

    private void OnKilogramsChecked(object? sender, RoutedEventArgs e)
    {
        Choose(sender, static (home, chosen) => home.SetUsePoundsAsync(!chosen));
    }

    private void OnPoundsChecked(object? sender, RoutedEventArgs e)
    {
        Choose(sender, static (home, chosen) => home.SetUsePoundsAsync(chosen));
    }

    private void OnKilometresChecked(object? sender, RoutedEventArgs e)
    {
        Choose(sender, static (home, chosen) => home.SetUseMilesAsync(!chosen));
    }

    private void OnMilesChecked(object? sender, RoutedEventArgs e)
    {
        Choose(sender, static (home, chosen) => home.SetUseMilesAsync(chosen));
    }

    private void Choose(object? sender, System.Func<HomeViewModel, bool, System.Threading.Tasks.Task> choose)
    {
        if (sender is RadioButton { IsChecked: true } && DataContext is HomeViewModel home)
        {
            Presentation.Detached.Run(choose(home, true));
        }
    }
}
