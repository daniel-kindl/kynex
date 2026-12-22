using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Kynex.App.Text;
using Kynex.App.Views;
using Kynex.Core.Progress;

namespace Kynex.App.Screens;

/// <summary>
/// A page with one metric at a time over all completed workouts (R11): the choice of the metric, two values as text and a
/// chart. The page of an exercise and the page of a cardio type build on it.
/// </summary>
/// <param name="context">The screen context.</param>
/// <param name="noValueKey">The key of the text for a metric that no workout has a value for.</param>
internal abstract class TrendViewModel(ScreenContext context, string noValueKey) : Screen(context)
{
    /// <summary>Gets the metrics. One is selected.</summary>
    public IReadOnlyList<MetricChoice> Metrics { get; protected init; } = [];

    /// <summary>Gets the latest value of the metric and the value to compare it with, each with its date.</summary>
    public ObservableCollection<DetailLine> Values { get; } = [];

    /// <summary>Gets the chart of the metric, or null when no workout has a value for it.</summary>
    public ExerciseChartData? Chart
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the name of the chart for a screen reader.</summary>
    public string ChartName
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether the metric has a value to show.</summary>
    public bool HasChart
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the text in place of the chart: that no workout has a value, or that the values are not read yet.</summary>
    public string NoValueText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Shows a metric.</summary>
    /// <param name="index">The place of the metric in <see cref="Metrics"/>.</param>
    /// <param name="points">The points of the metric, the oldest workout first.</param>
    /// <param name="comparedKey">The key of the label of the point to compare with.</param>
    /// <param name="compared">The point to compare the latest one with, or null when there is no point.</param>
    protected void ShowTrend(int index, IReadOnlyList<ExercisePoint> points, string comparedKey, ExercisePoint? compared)
    {
        ShowNoTrend(index, noValueKey);
        Chart = points.Count > 0 ? ToChart(points) : null;
        HasChart = Chart is not null;
        if (compared is null)
        {
            return;
        }

        ExercisePoint latest = points[^1];
        Values.Add(new DetailLine(Context.Formatter.Format(TextKey.EXERCISE_LATEST, Date(latest.StartedAt, latest.UtcOffset)), ValueText(latest.Value)));
        Values.Add(new DetailLine(Context.Formatter.Format(comparedKey, Date(compared.StartedAt, compared.UtcOffset)), ValueText(compared.Value)));
        ChartName = Context.Formatter.Format(
            TextKey.EXERCISE_CHART,
            Metrics[index].Name,
            Date(points[0].StartedAt, points[0].UtcOffset),
            Date(latest.StartedAt, latest.UtcOffset));
    }

    /// <summary>Selects a metric and shows a text in place of its values and its chart.</summary>
    /// <param name="index">The place of the metric in <see cref="Metrics"/>.</param>
    /// <param name="textKey">The key of the text, or null for no text.</param>
    protected void ShowNoTrend(int index, string? textKey)
    {
        for (int choice = 0; choice < Metrics.Count; choice++)
        {
            Metrics[choice].Update(choice == index);
        }

        Values.Clear();
        Chart = null;
        HasChart = false;
        ChartName = string.Empty;
        NoValueText = textKey is null ? string.Empty : Context.Formatter.Format(textKey);
    }

    /// <summary>Shows a value of the selected metric with its unit.</summary>
    /// <param name="value">The value in the canonical unit.</param>
    /// <returns>For example "122.5 kg", "8 reps" or "1:30".</returns>
    protected abstract string ValueText(decimal value);

    /// <summary>Converts a value of the selected metric to the display unit.</summary>
    /// <param name="value">The value in the canonical unit.</param>
    /// <returns>The value in the display unit.</returns>
    protected abstract decimal InDisplayUnit(decimal value);

    /// <summary>Gets the values of the value axis for the selected metric, the lowest place on the chart first.</summary>
    /// <param name="low">The lowest value in the display unit.</param>
    /// <param name="high">The highest value in the display unit.</param>
    /// <returns>The values.</returns>
    protected abstract IReadOnlyList<double> Ticks(double low, double high);

    /// <summary>Shows a value of the value axis.</summary>
    /// <param name="tick">The value in the display unit.</param>
    /// <returns>The value without its unit.</returns>
    protected abstract string TickText(double tick);

    /// <summary>Shows the local date of the start of a workout, in its stored offset, else in the zone of the device.</summary>
    /// <param name="startedAt">The start.</param>
    /// <param name="offset">The stored offset, or null.</param>
    /// <returns>For example "5 Dec".</returns>
    protected string Date(DateTimeOffset startedAt, TimeSpan? offset)
    {
        DateTimeOffset local = offset is { } stored ? startedAt.ToOffset(stored) : TimeZoneInfo.ConvertTime(startedAt, Context.TimeZone);
        return Context.Formatter.ShortDate(DateOnly.FromDateTime(local.DateTime), SessionText.Today(Context));
    }

    /// <summary>Rounds a value half away from zero to a whole number.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The whole number.</returns>
    protected static int Whole(decimal value)
    {
        return (int)decimal.Round(value, MidpointRounding.AwayFromZero);
    }

    private ExerciseChartData ToChart(IReadOnlyList<ExercisePoint> points)
    {
        ExerciseChartPoint[] shown = [.. points.Select(point => new ExerciseChartPoint(point.StartedAt, (double)InDisplayUnit(point.Value)))];
        IReadOnlyList<double> ticks = Ticks(shown.Min(static point => point.Value), shown.Max(static point => point.Value));
        ExercisePoint first = points[0];
        ExercisePoint last = points[^1];
        List<ChartLabel> dates = [new(first.StartedAt, Date(first.StartedAt, first.UtcOffset))];
        if (points.Count > 1)
        {
            dates.Add(new ChartLabel(last.StartedAt, Date(last.StartedAt, last.UtcOffset)));
        }

        return new ExerciseChartData(shown, [.. ticks.Select(tick => new ExerciseChartTick(tick, TickText(tick)))], dates);
    }
}
