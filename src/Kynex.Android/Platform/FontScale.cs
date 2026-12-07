using System;
using Android.Content.Res;
using Android.Util;

namespace Kynex.Android.Platform;

/// <summary>Converts a font token to the size for the OS font setting (AC-060).</summary>
internal static class FontScale
{
    /// <summary>
    /// Converts a font token in dp to the size for the OS font setting. Android converts sp to pixels with its
    /// non-linear font scale, and Avalonia counts in dp, so the result is divided by the density again.
    /// </summary>
    /// <param name="resources">The resources of the activity.</param>
    /// <param name="size">The font token in dp.</param>
    /// <returns>The font size in dp for the OS font setting.</returns>
    /// <exception cref="InvalidOperationException">The display metrics are not available.</exception>
    public static double ToFontSize(Resources? resources, double size)
    {
        DisplayMetrics metrics = resources?.DisplayMetrics ?? throw new InvalidOperationException("The display metrics are not available.");
        return TypedValue.ApplyDimension(ComplexUnitType.Sp, (float)size, metrics) / metrics.Density;
    }
}
