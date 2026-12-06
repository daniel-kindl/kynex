using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SkiaSharp;

namespace Kynex.App.Tests.Brand;

/// <summary>A vector asset that the tests read from an Android vector drawable or from an SVG file.</summary>
internal sealed partial class VectorArt
{
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    private VectorArt(float viewport, IReadOnlyList<VectorShape> shapes)
    {
        Viewport = viewport;
        Shapes = shapes;
    }

    public float Viewport { get; }

    public IReadOnlyList<VectorShape> Shapes { get; }

    public IEnumerable<SKPoint> Points => Shapes.SelectMany(shape => shape.Points);

    public static VectorArt LoadAndroid(string path)
    {
        XElement root = XDocument.Load(path).Root ?? throw new InvalidDataException(path);
        float width = Number(Required(root.Attribute(Android + "viewportWidth")));
        float height = Number(Required(root.Attribute(Android + "viewportHeight")));
        if (!width.Equals(height))
        {
            throw new InvalidDataException("The viewport must be square: " + path);
        }

        List<VectorShape> shapes = [.. root.Descendants("path").Select(element => Shape(
            BrandFiles.ResolveColor(Required(element.Attribute(Android + "fillColor"))),
            Required(element.Attribute(Android + "pathData"))))];
        return new VectorArt(width, shapes);
    }

    public static VectorArt LoadSvg(string path)
    {
        XElement root = XDocument.Load(path).Root ?? throw new InvalidDataException(path);
        float[] box = [.. Required(root.Attribute("viewBox")).Split(' ').Select(Number)];
        List<VectorShape> shapes = [.. root.Descendants().Where(element => string.Equals(element.Name.LocalName, "path", StringComparison.Ordinal)).Select(element => Shape(
            SKColor.Parse(Required(element.Attribute("fill"))),
            Required(element.Attribute("d"))))];
        return new VectorArt(box[2], shapes);
    }

    public SKBitmap Render(int size, SKColor? background = null, bool circleMask = false)
    {
        SKBitmap bitmap = new(size, size, SKColorType.Rgba8888, SKAlphaType.Premul);
        using SKCanvas canvas = new(bitmap);
        canvas.Clear(SKColors.Transparent);
        if (circleMask)
        {
            using SKPath clip = new();
            clip.AddCircle(size / 2f, size / 2f, size / 2f);
            canvas.ClipPath(clip, antialias: true);
        }

        if (background is { } fill)
        {
            canvas.Clear(fill);
        }

        float scale = size / Viewport;
        foreach (VectorShape shape in Shapes)
        {
            using SKPath path = new() { FillType = SKPathFillType.Winding };
            foreach (IReadOnlyList<SKPoint> contour in shape.Contours)
            {
                path.MoveTo(contour[0].X * scale, contour[0].Y * scale);
                foreach (SKPoint point in contour.Skip(1))
                {
                    path.LineTo(point.X * scale, point.Y * scale);
                }

                path.Close();
            }

            using SKPaint paint = new() { Color = shape.Color, IsAntialias = true, Style = SKPaintStyle.Fill };
            canvas.DrawPath(path, paint);
        }

        return bitmap;
    }

    private static VectorShape Shape(SKColor color, string data)
    {
        List<IReadOnlyList<SKPoint>> contours = [];
        List<SKPoint> current = [];
        float x = 0;
        float y = 0;
        MatchCollection tokens = Token.Matches(data);
        int index = 0;
        while (index < tokens.Count)
        {
            string command = tokens[index++].Value;
            switch (command)
            {
                case "M":
                case "L":
                    (x, y) = (Number(tokens[index++].Value), Number(tokens[index++].Value));
                    if (string.Equals(command, "M", StringComparison.Ordinal))
                    {
                        current = [];
                        contours.Add(current);
                    }

                    current.Add(new SKPoint(x, y));
                    break;
                case "H":
                    x = Number(tokens[index++].Value);
                    current.Add(new SKPoint(x, y));
                    break;
                case "V":
                    y = Number(tokens[index++].Value);
                    current.Add(new SKPoint(x, y));
                    break;
                case "Z":
                    break;
                default:
                    throw new InvalidDataException("Path command " + command + " is not allowed. Use M, L, H, V and Z.");
            }
        }

        return new VectorShape(color, data, contours);
    }

    private static string Required(XAttribute? attribute)
    {
        return attribute?.Value ?? throw new InvalidDataException("An attribute is missing.");
    }

    private static float Number(string text)
    {
        return float.Parse(text, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"[A-Za-z]|-?\d+(?:\.\d+)?", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Token { get; }
}
