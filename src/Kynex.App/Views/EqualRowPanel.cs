using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Kynex.App.Views;

/// <summary>
/// A row of choices with equal widths, such as a segmented control. When a choice does not fit on one line in its share
/// of the row, as with large text on a narrow screen, each choice takes the width of its label and an equal part of the
/// rest. When the labels do not fit in one row, the choices stack, each at the full width, so no label is cut off.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Panel brings the levels from Avalonia. The row adds no level of its own.")]
public sealed partial class EqualRowPanel : Panel
{
    private const double PIXEL_TOLERANCE = 0.001;

    private readonly List<double> _widths = [];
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

        _widths.Clear();
        foreach (Control child in Children)
        {
            child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
            _widths.Add(child.DesiredSize.Width);
        }

        double gaps = Spacing * (count - 1);
        double widest = _widths.Max();
        double width = double.IsInfinity(availableSize.Width) ? (widest * count) + gaps : availableSize.Width;
        double rest = width - gaps - _widths.Sum();
        _stacked = rest < 0;
        double height = 0;
        if (_stacked)
        {
            foreach (Control child in Children)
            {
                child.Measure(new Size(width, double.PositiveInfinity));
                height += child.DesiredSize.Height;
            }

            return new Size(width, height + gaps);
        }

        // A width of whole pixels, because the layout rounds a part of a pixel up and the last choice then ends past the row.
        double scale = LayoutHelper.GetLayoutScale(this);
        bool isEqual = widest <= (width - gaps) / count;
        for (int index = 0; index < count; index++)
        {
            double share = isEqual ? (width - gaps) / count : _widths[index] + (rest / count);
            _widths[index] = Math.Floor((share * scale) + PIXEL_TOLERANCE) / scale;
            Children[index].Measure(new Size(_widths[index], availableSize.Height));
            height = Math.Max(height, Children[index].DesiredSize.Height);
        }

        return new Size(width, height);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        // The gaps take the part of a pixel that the widths leave, so the last choice ends at the end of the row.
        double scale = LayoutHelper.GetLayoutScale(this);
        double gap = Children.Count > 1 ? (finalSize.Width - _widths.Sum()) / (Children.Count - 1) : 0;
        double left = 0;
        double top = 0;
        for (int index = 0; index < Children.Count; index++)
        {
            Control child = Children[index];
            if (_stacked)
            {
                child.Arrange(new Rect(0, top, finalSize.Width, child.DesiredSize.Height));
                top += child.DesiredSize.Height + Spacing;
            }
            else
            {
                child.Arrange(new Rect(LayoutHelper.RoundLayoutValue(left, scale), 0, _widths[index], finalSize.Height));
                left += _widths[index] + gap;
            }
        }

        return finalSize;
    }
}
