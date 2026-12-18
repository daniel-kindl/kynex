using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Kynex.App.Views;

/// <summary>Gives the icon geometry of a resource key, such as "IconSets".</summary>
public sealed class IconConverter : IValueConverter
{
    /// <summary>Gets the converter.</summary>
    public static IconConverter Instance { get; } = new();

    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is string key && Application.Current is { } application && application.TryGetResource(key, application.ActualThemeVariant, out object? geometry) && geometry is Geometry found
            ? found
            : AvaloniaProperty.UnsetValue;
    }

    /// <inheritdoc/>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
