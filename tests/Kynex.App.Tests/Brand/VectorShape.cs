using System.Collections.Generic;
using System.Linq;
using SkiaSharp;

namespace Kynex.App.Tests.Brand;

internal sealed record VectorShape(SKColor Color, string Data, IReadOnlyList<IReadOnlyList<SKPoint>> Contours)
{
    public IEnumerable<SKPoint> Points => Contours.SelectMany(contour => contour);
}
