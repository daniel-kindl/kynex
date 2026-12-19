using System;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;

namespace Kynex.App.Views;

/// <summary>
/// A row of choices with equal widths, such as a segmented control. When a choice does not fit on one line in its share
/// of the row, as with large text on a narrow screen, the choices stack, each at the full width, so no label is cut off.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Panel brings the levels from Avalonia. The row adds no level of its own.")]
public sealed partial class EqualRowPanel : Panel
{
    private bool _stacked;

    static EqualRowPanel()
    {
        AffectsMeasure<EqualRowPanel>(SpacingProperty);
    }

    /// <summary>Gets or sets the space between two choices.</summary>
    [GeneratedStyledProperty]
    public partial double Spacing { get; set; }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        int count = Children.Count;
        if (count == 0)
        {
            return default;
        }

        double widest = 0;
        foreach (Control child in Children)
        {
            child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
            widest = Math.Max(widest, child.DesiredSize.Width);
        }

        double share = (availableSize.Width - (Spacing * (count - 1))) / count;
        _stacked = !double.IsInfinity(availableSize.Width) && widest > share;
        double height = 0;
        if (_stacked)
        {
            foreach (Control child in Children)
            {
                child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
                height += child.DesiredSize.Height;
            }

            return new Size(availableSize.Width, height + (Spacing * (count - 1)));
        }

        double width = double.IsInfinity(availableSize.Width) ? (widest * count) + (Spacing * (count - 1)) : availableSize.Width;
        share = (width - (Spacing * (count - 1))) / count;
        foreach (Control child in Children)
        {
            child.Measure(new Size(share, availableSize.Height));
            height = Math.Max(height, child.DesiredSize.Height);
        }

        return new Size(width, height);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        int count = Children.Count;
        if (_stacked)
        {
            double top = 0;
            foreach (Control child in Children)
            {
                child.Arrange(new Rect(0, top, finalSize.Width, child.DesiredSize.Height));
                top += child.DesiredSize.Height + Spacing;
            }

            return finalSize;
        }

        double share = (finalSize.Width - (Spacing * (count - 1))) / count;
        double left = 0;
        foreach (Control child in Children)
        {
            child.Arrange(new Rect(left, 0, share, finalSize.Height));
            left += share + Spacing;
        }

        return finalSize;
    }
}
