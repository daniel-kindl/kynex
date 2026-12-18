using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Kynex.Core.Progress;

namespace Kynex.App.Views;

/// <summary>
/// The five heart rate zones as one bar of steps in the zone colors, with the zone numbers below. The current zone has an
/// outline and a bold number, and a marker shows where the heart rate is in the zones. Without a zone, the bar shows no
/// outline and no marker. The number and the outline carry the zone, so it never depends on color alone.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Control brings the levels from Avalonia. The bar adds no level of its own.")]
public sealed partial class ZoneBar : Control
{
    private const double STEP_HEIGHT = 10;
    private const double STEP_GAP = 4;

    /// <summary>The large bar of a cardio activity: segments 20 dp high, the current one 32 dp, all on one baseline.</summary>
    private const double LARGE_STEP_HEIGHT = 20;
    private const double LARGE_CURRENT_HEIGHT = 32;
    private const double LARGE_STEP_GAP = 6;
    private const double LARGE_RADIUS = 6;
    private const double MARKER_HEIGHT = 8;
    private const double RADIUS = 3;
    private const double OUTLINE = 2;
    private const double LABEL_GAP = 4;

    /// <summary>The gap between the current step and its ring, so the ring keeps its contrast on a light zone color.</summary>
    private const double RING_GAP = 2;
    private const double RING_SPACE = RING_GAP + OUTLINE;

    /// <summary>The horizontal inset of the first and the last step, so the ring and the marker stay inside the bar.</summary>
    private const double EDGE = MARKER_HEIGHT * 0.75;

    /// <summary>The strength of the other zones, so the current zone is the only one at full strength.</summary>
    private const double DIMMED = 0.35;

    static ZoneBar()
    {
        AffectsRender<ZoneBar>(ZoneProperty, PositionProperty);
        AffectsMeasure<ZoneBar>(FontSizeProperty, IsLargeProperty);
    }

    /// <summary>Gets or sets the current zone from 1 to 5, or 0 for none.</summary>
    [GeneratedStyledProperty]
    public partial int Zone { get; set; }

    /// <summary>Gets or sets where the heart rate is in the zones: 0 at the start of zone 1, 1 at the end of zone 5.</summary>
    [GeneratedStyledProperty]
    public partial double Position { get; set; }

    /// <summary>Gets or sets a value indicating whether the bar is the large one: segments 20 dp high and the current one 32 dp.</summary>
    [GeneratedStyledProperty]
    public partial bool IsLarge { get; set; }

    /// <summary>Gets or sets the size of the zone numbers.</summary>
    [GeneratedStyledProperty]
    public partial double FontSize { get; set; }

    /// <summary>Gives the resource key of the brush of a zone.</summary>
    /// <param name="zone">The zone from 1 to 5.</param>
    /// <returns>The key.</returns>
    internal static string BrushKey(int zone)
    {
        return string.Create(CultureInfo.InvariantCulture, $"Zone{zone}Brush");
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        return new Size(width, MARKER_HEIGHT + (2 * RING_SPACE) + TallestStep(IsLarge) + LABEL_GAP + Label("5", bold: false).Height);
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Render(context);
        int count = ZoneSettings.ZoneCount;
        bool large = IsLarge;
        double step = StepWidth(Bounds.Width, large);
        if (step <= 0)
        {
            return;
        }

        const double TOP = MARKER_HEIGHT + RING_SPACE;
        for (int zone = 1; zone <= count; zone++)
        {
            Rect area = StepArea(zone, Bounds.Width, large, Zone);
            double left = area.Left;
            double radius = large ? LARGE_RADIUS : RADIUS;
            bool current = zone == Zone;
            using (context.PushOpacity(current ? 1 : DIMMED))
            {
                context.DrawRectangle(Brush(BrushKey(zone)), pen: null, area, radius, radius);
            }

            if (current)
            {
                Rect ring = RingLine(zone, Bounds.Width, large);
                double ringRadius = radius + ((ring.Width - area.Width) / 2);
                context.DrawRectangle(brush: null, new Pen(Brush("TextPrimaryBrush"), OUTLINE), ring, ringRadius, ringRadius);
            }

            FormattedText label = Label(zone.ToString(CultureInfo.CurrentCulture), current);
            context.DrawText(label, new Point(left + ((step - label.Width) / 2), TOP + TallestStep(large) + RING_SPACE + LABEL_GAP));
        }

        if (Zone >= 1 && Zone <= count)
        {
            // The marker sits in the step of the zone, at the place of the value within the zone.
            double within = Math.Clamp((Math.Clamp(Position, 0, 1) * count) - (Zone - 1), 0, 1);
            double x = MarkerX(Zone, within, Bounds.Width, large);
            StreamGeometry marker = new();
            using (StreamGeometryContext stream = marker.Open())
            {
                stream.BeginFigure(new Point(x - (MARKER_HEIGHT * 0.75), 0), isFilled: true);
                stream.LineTo(new Point(x + (MARKER_HEIGHT * 0.75), 0));
                stream.LineTo(new Point(x, MARKER_HEIGHT - 1));
                stream.EndFigure(isClosed: true);
            }

            context.DrawGeometry(Brush("TextPrimaryBrush"), pen: null, marker);
        }
    }

    /// <summary>Gets the area of the step of a zone in a bar of a width.</summary>
    /// <param name="zone">The zone, from 1.</param>
    /// <param name="width">The width of the bar.</param>
    /// <returns>The area of the step, without its ring.</returns>
    internal static Rect StepArea(int zone, double width)
    {
        return StepArea(zone, width, large: false, current: zone);
    }

    /// <summary>Gets the area of the step of a zone. The steps of a large bar share one baseline, and the current step is taller.</summary>
    /// <param name="zone">The zone, from 1.</param>
    /// <param name="width">The width of the bar.</param>
    /// <param name="large">True for the large bar.</param>
    /// <param name="current">The current zone, or 0 for none.</param>
    /// <returns>The area of the step, without its ring.</returns>
    internal static Rect StepArea(int zone, double width, bool large, int current)
    {
        double step = StepWidth(width, large);
        double height = STEP_HEIGHT;
        if (large)
        {
            height = zone == current ? LARGE_CURRENT_HEIGHT : LARGE_STEP_HEIGHT;
        }

        double top = MARKER_HEIGHT + RING_SPACE + (TallestStep(large) - height);
        return new Rect(EDGE + ((zone - 1) * (step + StepGap(large))), top, step, height);
    }

    /// <summary>Gets the area of the ring of the current zone.</summary>
    /// <param name="zone">The zone, from 1.</param>
    /// <param name="width">The width of the bar.</param>
    /// <returns>The outer edge of the ring.</returns>
    internal static Rect RingBounds(int zone, double width)
    {
        return RingBounds(zone, width, large: false);
    }

    /// <summary>Gets the area of the ring of the current zone.</summary>
    /// <param name="zone">The zone, from 1.</param>
    /// <param name="width">The width of the bar.</param>
    /// <param name="large">True for the large bar.</param>
    /// <returns>The outer edge of the ring.</returns>
    internal static Rect RingBounds(int zone, double width, bool large)
    {
        return RingLine(zone, width, large).Inflate(OUTLINE / 2);
    }

    /// <summary>Gets the inner edge of the ring of the current zone.</summary>
    /// <param name="zone">The zone, from 1.</param>
    /// <param name="width">The width of the bar.</param>
    /// <returns>The inner edge of the ring stroke.</returns>
    internal static Rect RingInnerEdge(int zone, double width)
    {
        return RingInnerEdge(zone, width, large: false);
    }

    /// <summary>Gets the inner edge of the ring of the current zone.</summary>
    /// <param name="zone">The zone, from 1.</param>
    /// <param name="width">The width of the bar.</param>
    /// <param name="large">True for the large bar.</param>
    /// <returns>The inner edge of the ring stroke.</returns>
    internal static Rect RingInnerEdge(int zone, double width, bool large)
    {
        return RingLine(zone, width, large).Deflate(OUTLINE / 2);
    }

    /// <summary>Gets the center line of the ring stroke, which the bar draws.</summary>
    /// <param name="zone">The zone, from 1.</param>
    /// <param name="width">The width of the bar.</param>
    /// <param name="large">True for the large bar.</param>
    /// <returns>The rectangle of the stroke center.</returns>
    private static Rect RingLine(int zone, double width, bool large)
    {
        return StepArea(zone, width, large, zone).Inflate(RING_GAP + (OUTLINE / 2));
    }

    /// <summary>Gets the horizontal place of the marker tip.</summary>
    /// <param name="zone">The zone, from 1.</param>
    /// <param name="within">The place of the value within the zone, from 0 to 1.</param>
    /// <param name="width">The width of the bar.</param>
    /// <returns>The x of the marker tip.</returns>
    internal static double MarkerX(int zone, double within, double width)
    {
        return MarkerX(zone, within, width, large: false);
    }

    /// <summary>Gets the horizontal place of the marker tip.</summary>
    /// <param name="zone">The zone, from 1.</param>
    /// <param name="within">The place of the value within the zone, from 0 to 1.</param>
    /// <param name="width">The width of the bar.</param>
    /// <param name="large">True for the large bar.</param>
    /// <returns>The x of the marker tip.</returns>
    internal static double MarkerX(int zone, double within, double width, bool large)
    {
        Rect area = StepArea(zone, width, large, zone);
        return area.Left + (within * area.Width);
    }

    /// <summary>Gets the half width of the marker.</summary>
    internal static double MarkerHalfWidth => MARKER_HEIGHT * 0.75;

    private static double StepWidth(double width, bool large)
    {
        int count = ZoneSettings.ZoneCount;
        return (width - (2 * EDGE) - (StepGap(large) * (count - 1))) / count;
    }

    private static double StepGap(bool large)
    {
        return large ? LARGE_STEP_GAP : STEP_GAP;
    }

    private static double TallestStep(bool large)
    {
        return large ? LARGE_CURRENT_HEIGHT : STEP_HEIGHT;
    }

    private FormattedText Label(string text, bool bold)
    {
        Typeface typeface = new(TextElement.GetFontFamily(this), FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal);
        return new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, FontSize, Brush(bold ? "TextPrimaryBrush" : "TextSecondaryBrush"));
    }

    /// <summary>Finds a brush of the theme. Without the theme, as in a test without the application, nothing draws in it.</summary>
    /// <param name="key">The resource key.</param>
    /// <returns>The brush, or null.</returns>
    private IBrush? Brush(string key)
    {
        return this.TryFindResource(key, ActualThemeVariant, out object? value) ? value as IBrush : null;
    }
}
