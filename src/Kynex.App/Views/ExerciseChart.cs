using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Kynex.App.Views;

/// <summary>
/// Draws one value for each workout over time. Each workout has a dot while the dots have room, and the newest one always
/// has. The value axis does not start at zero, so it always has labels. The chart has no text of its own for a screen
/// reader: the view gives it a name.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Control brings the levels from Avalonia. The chart adds no level of its own.")]
public sealed partial class ExerciseChart : Control
{
    private const double LINE_THICKNESS = 2;
    private const double DOT_RADIUS = 3;
    private const double LAST_RADIUS = 5;
    private const double DOT_ROOM = 10;
    private const double LABEL_GAP = 8;
    private const double DATE_GAP = 4;

    static ExerciseChart()
    {
        AffectsRender<ExerciseChart>(DataProperty, FontSizeProperty);
        AffectsMeasure<ExerciseChart>(ChartHeightProperty);
    }

    /// <summary>Gets or sets what the chart shows, or null for an empty chart.</summary>
    [GeneratedStyledProperty]
    public partial ExerciseChartData? Data { get; set; }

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
        if (Data is not { Points.Count: > 0, Ticks.Count: > 1 } data)
        {
            return;
        }

        FormattedText[] labels = [.. data.Ticks.Select(tick => Text(tick.Text))];
        double left = labels.Max(static label => label.Width) + LABEL_GAP;
        double line = labels[0].Height;
        Rect plot = new(left, line / 2, Math.Max(0, Bounds.Width - left - LAST_RADIUS), Math.Max(0, Bounds.Height - (line * 2) - DATE_GAP));
        if (plot.Width <= 0 || plot.Height <= 0)
        {
            return;
        }

        DateTimeOffset from = data.Points[0].At;
        long span = (data.Points[^1].At - from).Ticks;
        double low = data.Ticks[0].Value;
        double high = data.Ticks[^1].Value;

        // The first dot stays clear of the value labels. One workout alone is in the middle.
        double X(DateTimeOffset at)
        {
            return span == 0
                ? plot.Center.X
                : plot.Left + LAST_RADIUS + (Math.Clamp((at - from).Ticks / (double)span, 0, 1) * (plot.Width - LAST_RADIUS));
        }

        double Y(double value)
        {
            return plot.Bottom - ((value - low) / (high - low) * plot.Height);
        }

        DrawValueAxis(context, data, labels, plot, Y);
        DrawValues(context, [.. data.Points.Select(point => new Point(X(point.At), Y(point.Value)))], plot);
        DrawDates(context, data, plot, X);
    }

    private void DrawValueAxis(DrawingContext context, ExerciseChartData data, FormattedText[] labels, Rect plot, Func<double, double> y)
    {
        Pen grid = new(Brush("BorderBrush"), 1);
        double lastTop = double.MaxValue;
        for (int index = 0; index < labels.Length; index++)
        {
            double at = y(data.Ticks[index].Value);
            context.DrawLine(grid, new Point(plot.Left, at), new Point(Bounds.Width, at));
            double top = at - (labels[index].Height / 2);

            // The values rise, so each label is above the one before. With a large font, a label that would overlap it is left out.
            if (top + labels[index].Height <= lastTop)
            {
                context.DrawText(labels[index], new Point(plot.Left - LABEL_GAP - labels[index].Width, top));
                lastTop = top;
            }
        }
    }

    private void DrawValues(DrawingContext context, Point[] points, Rect plot)
    {
        IBrush? brush = Brush("TextPrimaryBrush");
        if (points.Length > 1)
        {
            StreamGeometry geometry = new();
            using (StreamGeometryContext stream = geometry.Open())
            {
                stream.BeginFigure(points[0], isFilled: false);
                foreach (Point point in points.Skip(1))
                {
                    stream.LineTo(point);
                }

                stream.EndFigure(isClosed: false);
            }

            context.DrawGeometry(brush: null, new Pen(brush, LINE_THICKNESS, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), geometry);
        }

        if (points.Length * DOT_ROOM <= plot.Width)
        {
            foreach (Point point in points)
            {
                context.DrawEllipse(brush, pen: null, point, DOT_RADIUS, DOT_RADIUS);
            }
        }

        context.DrawEllipse(brush, new Pen(Brush("CanvasBrush"), 2), points[^1], LAST_RADIUS, LAST_RADIUS);
    }

    private void DrawDates(DrawingContext context, ExerciseChartData data, Rect plot, Func<DateTimeOffset, double> x)
    {
        double lastRight = double.MinValue;
        foreach (ChartLabel date in data.DateLabels)
        {
            FormattedText label = Text(date.Text);

            // Half of the lowest value label is below the plot. The dates start under it.
            double top = plot.Bottom + (label.Height / 2) + DATE_GAP;
            double left = Math.Clamp(x(date.At) - (label.Width / 2), 0, Math.Max(0, Bounds.Width - label.Width));
            if (left >= lastRight + LABEL_GAP)
            {
                context.DrawText(label, new Point(left, top));
                lastRight = left + label.Width;
            }
        }
    }

    private FormattedText Text(string text)
    {
        return new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(TextElement.GetFontFamily(this)), FontSize, Brush("TextSecondaryBrush"));
    }

    /// <summary>Finds a brush of the theme. Without the theme, as in a test without the application, nothing draws in it.</summary>
    /// <param name="key">The resource key.</param>
    /// <returns>The brush, or null.</returns>
    private IBrush? Brush(string key)
    {
        return this.TryFindResource(key, ActualThemeVariant, out object? value) ? value as IBrush : null;
    }
}
