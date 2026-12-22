using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia;
using Avalonia.Controls;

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

        bool isEqual = widest <= (width - gaps) / count;
        for (int index = 0; index < count; index++)
        {
            _widths[index] = isEqual ? (width - gaps) / count : _widths[index] + (rest / count);
            Children[index].Measure(new Size(_widths[index], availableSize.Height));
            height = Math.Max(height, Children[index].DesiredSize.Height);
        }

        return new Size(width, height);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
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
                child.Arrange(new Rect(left, 0, _widths[index], finalSize.Height));
                left += _widths[index] + Spacing;
            }
        }

        return finalSize;
    }
}
