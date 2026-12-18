using System;
using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Kynex.App.Views;

/// <summary>
/// The ring of a timed set (R24): a track and an arc on it that runs clockwise from the top. The arc is the part of the target that
/// has passed. At 1 it is a full circle. The remaining time is in the center of the ring as text, so the arc never carries the
/// time alone.
/// </summary>
[SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Control brings the levels from Avalonia. The ring adds no level of its own.")]
public sealed partial class CountdownRing : Control
{
    /// <summary>The width of the track and of the arc, in dp.</summary>
    public const double STROKE = 12;

    static CountdownRing()
    {
        AffectsRender<CountdownRing>(ProgressProperty, TrackProperty, FillProperty);
    }

    /// <summary>Gets or sets the part of the target that has passed, from 0 to 1.</summary>
    [GeneratedStyledProperty]
    public partial double Progress { get; set; }

    /// <summary>Gets or sets the brush of the track.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? Track { get; set; }

    /// <summary>Gets or sets the brush of the arc.</summary>
    [GeneratedStyledProperty]
    public partial IBrush? Fill { get; set; }

    /// <summary>Gives the angle of the arc in degrees.</summary>
    /// <param name="progress">The part of the target that has passed.</param>
    /// <returns>The sweep from 0 to 360.</returns>
    internal static double SweepDegrees(double progress)
    {
        return double.IsNaN(progress) ? 0 : Math.Clamp(progress, 0, 1) * 360;
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        double size = Math.Min(Bounds.Width, Bounds.Height);
        double radius = (size - STROKE) / 2;
        if (radius <= 0)
        {
            return;
        }

        Point center = new(Bounds.Width / 2, Bounds.Height / 2);
        if (Track is { } track)
        {
            context.DrawEllipse(brush: null, new Pen(track, STROKE), center, radius, radius);
        }

        double sweep = SweepDegrees(Progress);
        if (Fill is not { } fill || sweep <= 0)
        {
            return;
        }

        Pen pen = new(fill, STROKE, lineCap: PenLineCap.Round);
        if (sweep >= 359.99)
        {
            context.DrawEllipse(brush: null, new Pen(fill, STROKE), center, radius, radius);
            return;
        }

        double end = (sweep - 90) * Math.PI / 180;
        Point start = new(center.X, center.Y - radius);
        Point stop = new(center.X + (radius * Math.Cos(end)), center.Y + (radius * Math.Sin(end)));
        StreamGeometry geometry = new();
        using (StreamGeometryContext path = geometry.Open())
        {
            path.BeginFigure(start, isFilled: false);
            path.ArcTo(stop, new Size(radius, radius), rotationAngle: 0, isLargeArc: sweep > 180, SweepDirection.Clockwise);
            path.EndFigure(isClosed: false);
        }

        context.DrawGeometry(brush: null, pen, geometry);
    }
}
