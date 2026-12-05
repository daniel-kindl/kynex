using System;
using Avalonia;
using Avalonia.Controls;

namespace Kynex.App.Theme;

/// <summary>
/// Scales the font tokens of a view to the OS font setting (AC-060). Avalonia does not apply the Android font scale,
/// so the host gives the conversion and the view gets its own scaled copy of each token. The theme keeps the base
/// values, so a new scale never compounds an earlier one.
/// </summary>
internal static class TextScale
{
    private static readonly string[] s_keys = ["LabelFontSize", "BodyFontSize", "HeadingFontSize", "TitleFontSize", "MetricFontSize"];

    /// <summary>Writes the scaled font tokens into the resources of a view.</summary>
    /// <param name="root">The view. Its controls read the font tokens as dynamic resources.</param>
    /// <param name="scale">Converts a base size in dp to the size for the OS font setting.</param>
    /// <exception cref="InvalidOperationException">The Avalonia application has not started.</exception>
    public static void Apply(Control root, Func<double, double> scale)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(scale);
        Application application = Application.Current ?? throw new InvalidOperationException("The Avalonia application has not started.");
        foreach (string key in s_keys)
        {
            if (application.Styles.TryGetResource(key, theme: null, out object? value) && value is double size)
            {
                root.Resources[key] = Math.Round(scale(size), 1, MidpointRounding.AwayFromZero);
            }
        }
    }
}
