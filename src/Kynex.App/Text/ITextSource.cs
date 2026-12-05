using System.Diagnostics.CodeAnalysis;

namespace Kynex.App.Text;

/// <summary>Gives the visible text for a resource key (R-040). The Android app reads the Avalonia string resources.</summary>
internal interface ITextSource
{
    /// <summary>Gets the text of a key.</summary>
    /// <param name="key">A <see cref="TextKey"/> value.</param>
    /// <returns>The text in the current locale.</returns>
    string Get(string key);

    /// <summary>Gets the text of a key, if the resources have it.</summary>
    /// <param name="key">A resource key.</param>
    /// <param name="text">The text in the current locale, or null when no resource has the key.</param>
    /// <returns>True when a resource has the key.</returns>
    bool TryGet(string key, [NotNullWhen(true)] out string? text);
}
