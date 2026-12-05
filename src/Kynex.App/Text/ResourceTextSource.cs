using System.Diagnostics.CodeAnalysis;
using Avalonia;

namespace Kynex.App.Text;

/// <summary>Reads the visible text from the string resources of the running application.</summary>
internal sealed class ResourceTextSource : ITextSource
{
    /// <inheritdoc/>
    public string Get(string key)
    {
        return TryGet(key, out string? text) ? text : key;
    }

    /// <inheritdoc/>
    public bool TryGet(string key, [NotNullWhen(true)] out string? text)
    {
        if (Application.Current is { } application
            && application.TryGetResource(key, application.ActualThemeVariant, out object? value)
            && value is string found)
        {
            text = found;
            return true;
        }

        text = null;
        return false;
    }
}
