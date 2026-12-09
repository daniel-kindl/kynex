using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>Reads a resource of the running test application in the dark theme.</summary>
internal static class Resources
{
    public static Color Color(string key)
    {
        Assert.True(
            Application.Current!.TryGetResource(key, ThemeVariant.Dark, out object? value),
            $"The theme has no resource {key}.");
        return Assert.IsType<Color>(value);
    }

    public static double Size(string key)
    {
        Assert.True(
            Application.Current!.TryGetResource(key, ThemeVariant.Dark, out object? value),
            $"The theme has no resource {key}.");
        return Assert.IsType<double>(value);
    }
}
