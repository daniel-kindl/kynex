using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Kynex.App.Views;

/// <summary>
/// A line of a label and its value. When both fit on one line, the label is on the left and the value ends on the right
/// edge, so the values of a list share one edge. When they do not fit, as with large text on a narrow screen, the value
/// goes under the label and each has the full width, so no text wraps one letter to a line. The first child is
/// the label, the second the value. With <see cref="WrapsLabel"/>, the label may wrap on words next to the value, and
/// the value goes under it only when the longest word of the label does not fit.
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
        AffectsMeasure<LabelValuePanel>(SpacingProperty, WrapsLabelProperty);
    }

    /// <summary>Gets or sets a value indicating whether the label may wrap on words next to the value.</summary>
    [GeneratedStyledProperty]
    public partial bool WrapsLabel { get; set; }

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
        double neededLabelWidth = WrapsLabel ? labelWidth - LineWidthBeyondLongestWord(label) : labelWidth;
        _stacked = neededLabelWidth + Spacing + valueWidth > availableSize.Width;
        if (!_stacked)
        {
            double width = double.IsInfinity(availableSize.Width) ? labelWidth + Spacing + valueWidth : availableSize.Width;
            if (WrapsLabel && !double.IsInfinity(availableSize.Width))
            {
                label.Measure(new Size(Math.Max(0, width - Spacing - valueWidth), availableSize.Height));
            }

            return new Size(width, Math.Max(label.DesiredSize.Height, value.DesiredSize.Height));
        }

        Size bounded = new(availableSize.Width, availableSize.Height);
        label.Measure(bounded);
        value.Measure(bounded);
        return new Size(availableSize.Width, label.DesiredSize.Height + value.DesiredSize.Height);
    }

    /// <summary>How much wider the one-line text of the label is than its longest word: the width that wrapping can save.</summary>
    /// <param name="label">The label, a text block or a panel with one.</param>
    /// <returns>The width in dp, or 0 when the label has no text.</returns>
    private static double LineWidthBeyondLongestWord(Control label)
    {
        TextBlock? text = label as TextBlock ?? label.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault();
        if (text?.Text is not { Length: > 0 } content)
        {
            return 0;
        }

        Typeface typeface = new(text.FontFamily, text.FontStyle, text.FontWeight);
        double line = Width(content);
        double longest = content.Split(' ', StringSplitOptions.RemoveEmptyEntries).Max(Width);
        return Math.Max(0, line - longest);

        double Width(string part)
        {
            using TextLayout layout = new(part, typeface, text.FontSize, foreground: null);
            return layout.WidthIncludingTrailingWhitespace;
        }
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
