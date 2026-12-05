using System;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
namespace Kynex.App.Tests.Support;

/// <summary>The application of the headless UI tests. It uses the Kynex theme, as the Android host does.</summary>
internal sealed class TestApp : Application
{
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<TestApp>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new StyleInclude(new Uri("avares://Kynex.App.Tests/"))
        {
            Source = new Uri("avares://Kynex.App/Theme/KynexTheme.axaml"),
        });
    }
}
