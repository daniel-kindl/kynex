using System;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;

namespace Kynex.App.Views;

/// <summary>
/// A line of a label and its value. When both fit on one line, the label is on the left and the value ends on the right
/// edge, so the values of a list share one edge. When they do not fit, as with large text on a narrow screen, the value
/// goes under the label and each has the full width, so no text wraps one letter to a line (AC-060). The first child is
/// the label, the second the value.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Panel brings the levels from Avalonia. The line adds no level of its own.")]
public sealed partial class LabelValuePanel : Panel
{
    private bool _stacked;

    static LabelValuePanel()
    {
        AffectsMeasure<LabelValuePanel>(SpacingProperty);
    }

    /// <summary>Gets or sets the space between the label and the value on one line.</summary>
    [GeneratedStyledProperty]
    public partial double Spacing { get; set; }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count < 2)
        {
            return base.MeasureOverride(availableSize);
        }

        Control label = Children[0];
        Control value = Children[1];
        Size unbounded = new(double.PositiveInfinity, availableSize.Height);
        label.Measure(unbounded);
        value.Measure(unbounded);
        double labelWidth = label.DesiredSize.Width;
        double valueWidth = value.DesiredSize.Width;
        _stacked = labelWidth + Spacing + valueWidth > availableSize.Width;
        if (!_stacked)
        {
            double width = double.IsInfinity(availableSize.Width) ? labelWidth + Spacing + valueWidth : availableSize.Width;
            return new Size(width, Math.Max(label.DesiredSize.Height, value.DesiredSize.Height));
        }

        Size bounded = new(availableSize.Width, availableSize.Height);
        label.Measure(bounded);
        value.Measure(bounded);
        return new Size(availableSize.Width, label.DesiredSize.Height + value.DesiredSize.Height);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count < 2)
        {
            return base.ArrangeOverride(finalSize);
        }

        Control label = Children[0];
        Control value = Children[1];
        if (_stacked)
        {
            label.Arrange(new Rect(0, 0, finalSize.Width, label.DesiredSize.Height));
            value.Arrange(new Rect(0, label.DesiredSize.Height, finalSize.Width, value.DesiredSize.Height));
            return finalSize;
        }

        double valueWidth = value.DesiredSize.Width;
        label.Arrange(new Rect(0, 0, Math.Max(0, finalSize.Width - valueWidth - Spacing), finalSize.Height));
        value.Arrange(new Rect(finalSize.Width - valueWidth, 0, valueWidth, finalSize.Height));
        return finalSize;
    }
}
