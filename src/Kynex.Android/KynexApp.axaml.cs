using Avalonia;
using Avalonia.Markup.Xaml;

namespace Kynex.Android;

/// <summary>The Kynex Avalonia application.</summary>
public sealed class KynexApp : Application
{
    /// <summary>Loads the application markup.</summary>
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>Completes the start. The activity sets its view: the workout app, or the smoke harness.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
    }
}
