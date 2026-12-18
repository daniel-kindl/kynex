using System;
using System.Collections.Generic;
using Kynex.Core.Progress;

namespace Kynex.App.Views;

/// <summary>
/// What a heart rate chart shows: the covered intervals in a time range, the zone boundaries and the labels of the time
/// axis. A time in the range that no interval covers is a gap, and the chart draws it as a gap (R15).
/// </summary>
/// <param name="Points">The covered intervals in time order. A line breaks where an interval does not start at the end of the one before.</param>
/// <param name="From">The start of the time axis.</param>
/// <param name="To">The end of the time axis.</param>
/// <param name="Boundaries">The six zone boundaries in bpm, or an empty list without zones.</param>
/// <param name="TimeLabels">The labels of the time axis.</param>
/// <param name="MarksLast">True when the last value is live and the chart marks it.</param>
public sealed record HeartRateChartData(
    IReadOnlyList<HeartRatePoint> Points,
    DateTimeOffset From,
    DateTimeOffset To,
    IReadOnlyList<int> Boundaries,
    IReadOnlyList<ChartLabel> TimeLabels,
    bool MarksLast);
