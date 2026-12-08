using System;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Kynex.App.Views;

/// <summary>
/// The round mark of a choice on Progress (AC-039): an empty circle, or a filled circle with a dot when the choice is
/// selected. It draws what the three ellipses of the Fluent radio button draw, as one control, so that a long list of
/// choices makes fewer controls. The radio button keeps its role, its group and its name for a screen reader.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Control brings 8 levels from Avalonia. The mark adds no level of its own.")]
public sealed partial class RadioGlyph : Control
{
    /// <summary>The size of the circle, as in the Fluent radio button.</summary>
    private const double CIRCLE = 20d;

    /// <summary>The size of the dot of a selected choice.</summary>
    private const double DOT = 8d;

    static RadioGlyph()
    {
        AffectsRender<RadioGlyph>(
            IsCheckedProperty,
            FillProperty,
            StrokeProperty,
            CheckedFillProperty,
            CheckedStrokeProperty,
            DotFillProperty,
            StrokeThicknessProperty);
    }

    /// <summary>Gets or sets a value indicating whether the choice is selected.</summary>
    [GeneratedStyledProperty]
    public partial bool? IsChecked { get; set; }

    /// <summary>Gets or sets the fill of the circle of a choice that is not selected.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? Fill { get; set; }

    /// <summary>Gets or sets the outline of the circle of a choice that is not selected.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? Stroke { get; set; }

    /// <summary>Gets or sets the fill of the circle of a selected choice.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? CheckedFill { get; set; }

    /// <summary>Gets or sets the outline of the circle of a selected choice.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? CheckedStroke { get; set; }

    /// <summary>Gets or sets the fill of the dot of a selected choice.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? DotFill { get; set; }

    /// <summary>Gets or sets the width of the outline of the circle.</summary>
    [GeneratedStyledProperty]
    public partial double StrokeThickness { get; set; }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Rect bounds = new(Bounds.Size);
        Rect circle = new Rect(
            (bounds.Width - CIRCLE) / 2d,
            (bounds.Height - CIRCLE) / 2d,
            CIRCLE,
            CIRCLE).Deflate(StrokeThickness / 2d);
        bool selected = IsChecked == true;
        IBrush? fill = selected ? CheckedFill : Fill;
        IBrush? stroke = selected ? CheckedStroke : Stroke;
        IPen? pen = stroke is null || StrokeThickness <= 0d ? null : new Pen(stroke, StrokeThickness);
        context.DrawEllipse(fill, pen, circle);
        if (selected && DotFill is { } dot)
        {
            context.DrawEllipse(dot, pen: null, new Rect((bounds.Width - DOT) / 2d, (bounds.Height - DOT) / 2d, DOT, DOT));
        }
    }
}
