using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Kynex.App.Views;

/// <summary>Gives the brush of a heart rate zone from its number, and the border brush for 0, the time outside the zones.</summary>
public sealed class ZoneBrushConverter : IValueConverter
{
    /// <summary>Gets the converter.</summary>
    public static ZoneBrushConverter Instance { get; } = new();

    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string key = value is int zone and >= 1 ? ZoneBar.BrushKey(zone) : "BorderBrush";
        return Application.Current is { } application && application.TryGetResource(key, application.ActualThemeVariant, out object? brush) && brush is IBrush found
            ? found
            : AvaloniaProperty.UnsetValue;
    }

    /// <inheritdoc/>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
