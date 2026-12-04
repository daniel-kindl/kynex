using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Kynex.Android.Smoke;

namespace Kynex.Android;

/// <summary>The Kynex Avalonia application.</summary>
public sealed partial class KynexApp : Application
{
    /// <summary>Loads the application markup.</summary>
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>Shows the smoke check view.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            singleView.MainView = new SmokeView { DataContext = new SmokeViewModel() };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
