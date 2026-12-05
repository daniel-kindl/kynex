namespace Kynex.App.Text;

/// <summary>Gives the visible text for a resource key (R-040). The Android app reads the Avalonia string resources.</summary>
internal interface ITextSource
{
    /// <summary>Gets the text of a key.</summary>
    /// <param name="key">A <see cref="TextKey"/> value.</param>
    /// <returns>The text in the current locale.</returns>
    string Get(string key);
}
