using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Kynex.Core.Progress;

namespace Kynex.App.Views;

/// <summary>
/// Draws the heart rate over time. A line connects only intervals that touch, so a gap, a pause or a stale value is never
/// bridged (R15). Each gap in the time range is hatched. With zones, the zone bands lie behind the line in the zone
/// colors, and each band carries its zone number, so the bands do not depend on color alone. The chart has no text of
/// its own for a screen reader: the view gives it a name.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Control brings the levels from Avalonia. The chart adds no level of its own.")]
public sealed partial class HeartRateChart : Control
{
    private const double LINE_THICKNESS = 2;
    private const double HATCH_STEP = 6;
    private const double MARK_RADIUS = 4;
    private const double LABEL_GAP = 4;
    private const double LOWEST_SPAN = 20;
    private const double MARGIN_BPM = 5;
    private const double BAND_OPACITY = 0.25;

    /// <summary>Gets the strength at which the chart draws the zone bands.</summary>
    internal static double BandOpacity => BAND_OPACITY;

    static HeartRateChart()
    {
        AffectsRender<HeartRateChart>(DataProperty, ShowBandsProperty, ShowAxesProperty, FontSizeProperty);
        AffectsMeasure<HeartRateChart>(ChartHeightProperty);
    }

    /// <summary>Gets or sets what the chart shows, or null for an empty chart.</summary>
    [GeneratedStyledProperty]
    public partial HeartRateChartData? Data { get; set; }

    /// <summary>Gets or sets a value indicating whether the zone bands show behind the line.</summary>
    [GeneratedStyledProperty]
    public partial bool ShowBands { get; set; }

    /// <summary>Gets or sets a value indicating whether the axis labels show.</summary>
    [GeneratedStyledProperty]
    public partial bool ShowAxes { get; set; }

    /// <summary>Gets or sets the size of the axis labels.</summary>
    [GeneratedStyledProperty]
    public partial double FontSize { get; set; }

    /// <summary>Gets or sets the height of the chart.</summary>
    [GeneratedStyledProperty]
    public partial double ChartHeight { get; set; }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
        return new Size(width, ChartHeight);
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Render(context);
        if (Data is not { } data || data.To <= data.From || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        HeartRatePoint[] points = Visible(data);
        bool bands = ShowBands && data.Boundaries.Count == ZoneSettings.ZoneCount + 1;
        (double low, double high) = Range(points, bands ? data.Boundaries : []);
        Typeface typeface = new(TextElement.GetFontFamily(this));
        IBrush? secondary = Brush("TextSecondaryBrush");
        Rect plot = Plot(data, bands, typeface, secondary);
        if (plot.Width <= 0 || plot.Height <= 0)
        {
            return;
        }

        double X(DateTimeOffset at)
        {
            double share = (at - data.From).Ticks / (double)(data.To - data.From).Ticks;
            return plot.Left + (Math.Clamp(share, 0, 1) * plot.Width);
        }

        double Y(double bpm)
        {
            return plot.Bottom - ((Math.Clamp(bpm, low, high) - low) / (high - low) * plot.Height);
        }

        if (bands)
        {
            DrawBands(context, data.Boundaries, plot, Y, typeface);
        }

        DrawGaps(context, data, points, plot, X);
        DrawLines(context, points, X, Y);
        if (data.MarksLast && points.Length > 0)
        {
            HeartRatePoint last = points[^1];
            context.DrawEllipse(Brush("TextPrimaryBrush"), new Pen(Brush("SurfaceBrush"), 2), new Point(X(last.End), Y(last.BeatsPerMinute)), MARK_RADIUS, MARK_RADIUS);
        }

        if (ShowAxes)
        {
            DrawAxes(context, data, plot, X, Y, typeface, secondary, bands);
        }
    }

    /// <summary>
    /// Selects the intervals in the time range. A live value starts at the end of the range and has no length yet, so the
    /// range includes its end.
    /// </summary>
    /// <param name="data">The chart data.</param>
    /// <returns>The intervals in time order.</returns>
    internal static HeartRatePoint[] Visible(HeartRateChartData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return [.. data.Points.Where(point => point.End >= data.From && point.Start <= data.To)];
    }

    /// <summary>Finds the area of the line: the bounds without the space of the axis labels.</summary>
    /// <param name="data">The chart data.</param>
    /// <param name="bands">True when the zone bands show.</param>
    /// <param name="typeface">The typeface of the labels.</param>
    /// <param name="brush">The brush of the labels.</param>
    /// <returns>The area.</returns>
    private Rect Plot(HeartRateChartData data, bool bands, Typeface typeface, IBrush? brush)
    {
        double left = 0;
        double right = MARK_RADIUS;
        double bottom = 0;
        double top = MARK_RADIUS;
        if (ShowAxes)
        {
            FormattedText digit = Text("0", typeface, brush);
            left = (bands ? data.Boundaries.Max(boundary => Text(Count(boundary), typeface, brush).Width) : 0) + LABEL_GAP;
            right = bands ? digit.Width + (LABEL_GAP * 2) : MARK_RADIUS;
            bottom = digit.Height + LABEL_GAP;
            top = Math.Max(top, digit.Height / 2);
        }

        return new Rect(left, top, Math.Max(0, Bounds.Width - left - right), Math.Max(0, Bounds.Height - top - bottom));
    }

    private static (double Low, double High) Range(HeartRatePoint[] points, IReadOnlyList<int> boundaries)
    {
        double low = points.Length > 0 ? points.Min(static point => point.BeatsPerMinute) - MARGIN_BPM : double.MaxValue;
        double high = points.Length > 0 ? points.Max(static point => point.BeatsPerMinute) + MARGIN_BPM : double.MinValue;
        if (boundaries.Count > 0)
        {
            low = Math.Min(low, boundaries[0] - MARGIN_BPM);
            high = Math.Max(high, boundaries[^1]);
        }

        if (high - low < LOWEST_SPAN)
        {
            double middle = (high + low) / 2;
            (low, high) = (middle - (LOWEST_SPAN / 2), middle + (LOWEST_SPAN / 2));
        }

        return (low, high);
    }

    private void DrawBands(DrawingContext context, IReadOnlyList<int> boundaries, Rect plot, Func<double, double> y, Typeface typeface)
    {
        for (int zone = 0; zone < ZoneSettings.ZoneCount; zone++)
        {
            double upper = y(boundaries[zone + 1]);
            double lower = y(boundaries[zone]);
            if (lower <= upper)
            {
                continue;
            }

            // The bands stay behind the line: at a quarter strength the line keeps its contrast on the light zone hues.
            using (context.PushOpacity(BAND_OPACITY))
            {
                context.DrawRectangle(Brush(ZoneBar.BrushKey(zone + 1)), pen: null, new Rect(plot.Left, upper, plot.Width, lower - upper));
            }

            if (ShowAxes)
            {
                FormattedText number = Text(Count(zone + 1), typeface, Brush("TextPrimaryBrush"));
                if (number.Height <= lower - upper + LABEL_GAP)
                {
                    context.DrawText(number, new Point(plot.Right + LABEL_GAP, ((upper + lower) / 2) - (number.Height / 2)));
                }
            }
        }
    }

    private void DrawGaps(DrawingContext context, HeartRateChartData data, HeartRatePoint[] points, Rect plot, Func<DateTimeOffset, double> x)
    {
        Pen hatch = new(Brush("BorderBrush"), 1.5);
        foreach ((DateTimeOffset start, DateTimeOffset end) in Gaps(data, points))
        {
            Rect area = new(x(start), plot.Top, Math.Max(1, x(end) - x(start)), plot.Height);
            using (context.PushClip(area))
            {
                for (double offset = area.Left - area.Height; offset < area.Right; offset += HATCH_STEP)
                {
                    context.DrawLine(hatch, new Point(offset, area.Bottom), new Point(offset + area.Height, area.Top));
                }
            }
        }
    }

    /// <summary>Finds the gaps of a chart: each time in its range that no interval covers, however short (HR-001).</summary>
    /// <param name="data">The chart data.</param>
    /// <param name="points">The intervals in the range, in time order.</param>
    /// <returns>The gaps in time order.</returns>
    internal static IEnumerable<(DateTimeOffset Start, DateTimeOffset End)> Gaps(HeartRateChartData data, IReadOnlyList<HeartRatePoint> points)
    {
        DateTimeOffset coveredUntil = data.From;
        foreach (HeartRatePoint point in points)
        {
            if (point.Start > coveredUntil)
            {
                yield return (coveredUntil, point.Start);
            }

            if (point.End > coveredUntil)
            {
                coveredUntil = point.End;
            }
        }

        if (data.To > coveredUntil)
        {
            yield return (coveredUntil, data.To);
        }
    }

    private void DrawLines(DrawingContext context, HeartRatePoint[] points, Func<DateTimeOffset, double> x, Func<double, double> y)
    {
        Pen line = new(Brush("TextPrimaryBrush"), LINE_THICKNESS, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        StreamGeometry geometry = new();
        using (StreamGeometryContext stream = geometry.Open())
        {
            HeartRatePoint? previous = null;
            foreach (HeartRatePoint point in points)
            {
                if (previous is null || point.Start > previous.End)
                {
                    if (previous is not null)
                    {
                        stream.LineTo(new Point(x(previous.End), y(previous.BeatsPerMinute)));
                        stream.EndFigure(isClosed: false);
                    }

                    stream.BeginFigure(new Point(x(point.Start), y(point.BeatsPerMinute)), isFilled: false);
                }
                else
                {
                    stream.LineTo(new Point(x(point.Start), y(point.BeatsPerMinute)));
                }

                previous = point;
            }

            if (previous is not null)
            {
                stream.LineTo(new Point(x(previous.End), y(previous.BeatsPerMinute)));
                stream.EndFigure(isClosed: false);
            }
        }

        context.DrawGeometry(brush: null, line, geometry);
    }

    private void DrawAxes(DrawingContext context, HeartRateChartData data, Rect plot, Func<DateTimeOffset, double> x, Func<double, double> y, Typeface typeface, IBrush? brush, bool bands)
    {
        if (bands)
        {
            // The limits rise, so each label is above the one before. A label that would overlap it, as with a large font
            // on a low chart, is left out: the zone numbers on the right still name each band.
            double lastTop = double.MaxValue;
            foreach (int boundary in data.Boundaries.Take(ZoneSettings.ZoneCount))
            {
                FormattedText label = Text(Count(boundary), typeface, brush);
                double top = y(boundary) - (label.Height / 2);
                if (top + label.Height > lastTop)
                {
                    continue;
                }

                context.DrawText(label, new Point(plot.Left - LABEL_GAP - label.Width, top));
                lastTop = top;
            }
        }

        double lastRight = double.MinValue;
        foreach (ChartLabel time in data.TimeLabels)
        {
            FormattedText label = Text(time.Text, typeface, brush);
            double left = Math.Clamp(x(time.At) - (label.Width / 2), 0, Math.Max(0, Bounds.Width - label.Width));
            if (left < lastRight + LABEL_GAP)
            {
                continue;
            }

            context.DrawText(label, new Point(left, plot.Bottom + LABEL_GAP));
            lastRight = left + label.Width;
        }
    }

    private FormattedText Text(string text, Typeface typeface, IBrush? brush)
    {
        return new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, FontSize, brush);
    }

    private static string Count(int value)
    {
        return value.ToString("N0", CultureInfo.CurrentCulture);
    }

    /// <summary>Finds a brush of the theme. Without the theme, as in a test without the application, nothing draws in it.</summary>
    /// <param name="key">The resource key.</param>
    /// <returns>The brush, or null.</returns>
    private IBrush? Brush(string key)
    {
        return this.TryFindResource(key, ActualThemeVariant, out object? value) ? value as IBrush : null;
    }
}
