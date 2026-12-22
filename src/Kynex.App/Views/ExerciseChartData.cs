using System.Collections.Generic;

namespace Kynex.App.Views;

/// <summary>What an exercise chart shows: one value for each workout, and the labels of both axes.</summary>
/// <param name="Points">The values in time order.</param>
/// <param name="Ticks">The labeled values of the value axis, the lowest first. The first and the last are the range of the axis.</param>
/// <param name="DateLabels">The labels of the time axis.</param>
public sealed record ExerciseChartData(IReadOnlyList<ExerciseChartPoint> Points, IReadOnlyList<ExerciseChartTick> Ticks, IReadOnlyList<ChartLabel> DateLabels);
