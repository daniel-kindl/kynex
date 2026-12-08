using System;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Kynex.App.Screens;

namespace Kynex.App.Views;

/// <summary>
/// One bar of a Progress chart as one control (AC-039, AC-064): the value on top, the bar or the dashed outline of a
/// missing value, the base line and the date below. The bar draws its texts and shapes itself, so a chart of many bars
/// makes one control for each bar in place of a tree of controls. The markup gives the bar its name for a screen reader,
/// its brushes and its font size.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Control brings 8 levels from Avalonia. The bar adds no level of its own.")]
public sealed partial class ChartBarView : Control
{
    /// <summary>The space between the value, the plot, the base line and the date, as in the earlier template.</summary>
    private const double GAP = 4d;

    /// <summary>The space at each side of the bar.</summary>
    private const double INSET = 8d;

    /// <summary>The height of the outline of a missing value.</summary>
    private const double MISSING = 32d;

    /// <summary>The radius of the top corners of the bar.</summary>
    private const double CORNER = 4d;

    private static readonly FontFeatureCollection s_tabular = [FontFeature.Parse("+tnum")];

    private TextLayout? _value;
    private TextLayout? _label;

    static ChartBarView()
    {
        // The text layouts hold their brush, so a new text brush makes new layouts.
        AffectsMeasure<ChartBarView>(ValueTextProperty, LabelProperty, FontSizeProperty, FontFamilyProperty, ValueBrushProperty, LabelBrushProperty);
        AffectsRender<ChartBarView>(BarHeightProperty, IsMissingProperty, BarBrushProperty, BaseLineBrushProperty);
    }

    /// <summary>Gets the smallest width of a bar: 64 dp, as in the earlier template.</summary>
    public static double MinimumWidth => 64d;

    /// <summary>Gets or sets the value as text, above the bar.</summary>
    [GeneratedStyledProperty]
    public partial string? ValueText { get; set; }

    /// <summary>Gets or sets the date, below the base line.</summary>
    [GeneratedStyledProperty]
    public partial string? Label { get; set; }

    /// <summary>Gets or sets the height of the bar, from 0 to <see cref="ProgressChart.PlotHeight"/>.</summary>
    [GeneratedStyledProperty]
    public partial double BarHeight { get; set; }

    /// <summary>Gets or sets a value indicating whether the workout has no value. The bar then shows a dashed outline.</summary>
    [GeneratedStyledProperty]
    public partial bool IsMissing { get; set; }

    /// <summary>Gets or sets the size of the texts.</summary>
    [GeneratedStyledProperty(AddOwnerFrom = typeof(TextElement))]
    public partial double FontSize { get; set; }

    /// <summary>Gets or sets the font of the texts.</summary>
    [GeneratedStyledProperty(AddOwnerFrom = typeof(TextElement))]
    public partial FontFamily FontFamily { get; set; }

    /// <summary>Gets or sets the brush of the value text.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? ValueBrush { get; set; }

    /// <summary>Gets or sets the brush of the date and of the outline of a missing value.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? LabelBrush { get; set; }

    /// <summary>Gets or sets the brush of the bar.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? BarBrush { get; set; }

    /// <summary>Gets or sets the brush of the base line.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? BaseLineBrush { get; set; }

    /// <summary>Gets the width of the value text after the last measure.</summary>
    public double ValueWidth => _value?.WidthIncludingTrailingWhitespace ?? 0d;

    /// <summary>Gets the width of the date after the last measure.</summary>
    public double LabelWidth => _label?.WidthIncludingTrailingWhitespace ?? 0d;

    /// <summary>Gets the height of one line of text after the last measure.</summary>
    public double TextHeight => Math.Max(Line(_value), Line(_label));

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new BarPeer(this);
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        _value?.Dispose();
        _label?.Dispose();
        _value = Layout(ValueText, ValueBrush);
        _label = Layout(Label, LabelBrush);
        // A text block rounds its width up to a whole pixel, so a bar as wide as its text does the same.
        double width = Math.Max(MinimumWidth, Math.Ceiling(Math.Max(ValueWidth, LabelWidth)));
        double height = Line(_value) + GAP + ProgressChart.PlotHeight + GAP + 1d + GAP + Line(_label);
        return new Size(width, height);
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_value is null || _label is null)
        {
            return;
        }

        double width = Bounds.Width;
        _value.Draw(context, new Point(Center(width, ValueWidth), 0d));
        double plotTop = Line(_value) + GAP;
        double plotBottom = plotTop + ProgressChart.PlotHeight;
        double barWidth = Math.Max(0d, width - (2d * INSET));
        double barHeight = Math.Min(BarHeight, ProgressChart.PlotHeight);
        if (!IsMissing && barHeight > 0d && BarBrush is { } fill)
        {
            context.DrawGeometry(fill, pen: null, TopRounded(new Rect(INSET, plotBottom - barHeight, barWidth, barHeight)));
        }

        if (IsMissing && LabelBrush is { } stroke)
        {
            // A missing value is an empty dashed outline, not a bar of zero.
            Pen dashed = new(stroke, 1d, new DashStyle([4d, 2d], 0d));
            context.DrawRectangle(brush: null, dashed, new Rect(INSET + 0.5d, plotBottom - MISSING + 0.5d, barWidth - 1d, MISSING - 1d));
        }

        double lineTop = plotBottom + GAP;
        if (BaseLineBrush is { } line)
        {
            context.FillRectangle(line, new Rect(0d, lineTop, width, 1d));
        }

        _label.Draw(context, new Point(Center(width, LabelWidth), lineTop + 1d + GAP));
    }

    /// <summary>
    /// Gets the left edge of a text in the middle of the bar, as a centered text block places it: the box of the text is
    /// rounded up to a whole pixel and placed on a whole pixel, and the text is in the middle of its box.
    /// </summary>
    /// <param name="width">The width of the bar.</param>
    /// <param name="text">The width of the text.</param>
    /// <returns>The left edge.</returns>
    private static double Center(double width, double text)
    {
        double box = Math.Ceiling(text);
        return Math.Round((width - box) / 2d, MidpointRounding.ToEven) + ((box - text) / 2d);
    }

    /// <summary>Gets the height of a text line, rounded up to a whole pixel as a text block does.</summary>
    /// <param name="layout">The text layout.</param>
    /// <returns>The height.</returns>
    private static double Line(TextLayout? layout)
    {
        return layout is null ? 0d : Math.Ceiling(layout.Height);
    }

    private static StreamGeometry TopRounded(Rect rect)
    {
        double radius = Math.Min(CORNER, Math.Min(rect.Width, rect.Height) / 2d);
        StreamGeometry geometry = new();
        using StreamGeometryContext path = geometry.Open();
        path.BeginFigure(rect.BottomLeft, isFilled: true);
        path.LineTo(new Point(rect.Left, rect.Top + radius));
        path.ArcTo(new Point(rect.Left + radius, rect.Top), new Size(radius, radius), 0d, isLargeArc: false, SweepDirection.Clockwise);
        path.LineTo(new Point(rect.Right - radius, rect.Top));
        path.ArcTo(new Point(rect.Right, rect.Top + radius), new Size(radius, radius), 0d, isLargeArc: false, SweepDirection.Clockwise);
        path.LineTo(rect.BottomRight);
        path.EndFigure(isClosed: true);
        return geometry;
    }

    private TextLayout Layout(string? text, IBrush? brush)
    {
        return new TextLayout(
            text ?? string.Empty,
            new Typeface(FontFamily),
            FontSize,
            brush,
            textAlignment: TextAlignment.Center,
            fontFeatures: s_tabular);
    }

    /// <summary>
    /// Shows a bar to a screen reader as one text element. Its name comes from the markup: the date and the value.
    /// </summary>
    /// <param name="owner">The bar.</param>
    private sealed class BarPeer(ChartBarView owner) : ControlAutomationPeer(owner)
    {
        /// <inheritdoc/>
        protected override AutomationControlType GetAutomationControlTypeCore()
        {
            return AutomationControlType.Text;
        }

        /// <inheritdoc/>
        protected override bool IsContentElementCore()
        {
            return true;
        }

        /// <inheritdoc/>
        protected override bool IsControlElementCore()
        {
            return true;
        }
    }
}
