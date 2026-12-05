using Avalonia;

namespace Kynex.App.Text;

/// <summary>Reads the visible text from the string resources of the running application.</summary>
internal sealed class ResourceTextSource : ITextSource
{
    /// <inheritdoc/>
    public string Get(string key)
    {
        return Application.Current is { } application
            && application.TryGetResource(key, application.ActualThemeVariant, out object? value)
            && value is string text
                ? text
                : key;
    }
}
