using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;

namespace Kynex.App.Screens;

/// <summary>
/// A bar chart of one value for each workout, the oldest first. The title has the unit. A workout with no value shows an
/// empty outline marked No value, and a cue counts them. The summary is the text alternative of the chart, and the
/// table shows the same values as text.
/// </summary>
/// <param name="formatter">The formatter of the texts.</param>
internal sealed class ProgressChart(ValueFormatter formatter) : ObservableObject
{
    private const decimal SECONDS_PER_HOUR = 3600m;

    /// <summary>Gets the height of the plot area in dp. The highest value fills it.</summary>
    public static double PlotHeight => 120d;

    /// <summary>Gets the title with the unit.</summary>
    public string Title
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the value at the top of the axis: the highest value.</summary>
    public string AxisTopText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the value at the bottom of the axis: zero.</summary>
    public string AxisBottomText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the bars, the oldest workout first.</summary>
    public ObservableCollection<ChartBar> Bars { get; } = [];

    /// <summary>Gets the text alternative of the chart.</summary>
    public string Summary
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether a workout has no value.</summary>
    public bool HasMissing
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the cue that counts the workouts with no value.</summary>
    public string MissingText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the table shows in place of the bars.</summary>
    public bool ShowsTable
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowsBars));
            }
        }
    }

    /// <summary>Gets a value indicating whether the bars show.</summary>
    public bool ShowsBars => !ShowsTable;

    /// <summary>Shows the values of a series.</summary>
    /// <param name="title">The title with the unit.</param>
    /// <param name="points">The values, the oldest workout first.</param>
    /// <param name="format">Shows a value with no unit.</param>
    public void Show(string title, IReadOnlyList<ChartPoint> points, Func<decimal, string> format)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(format);
        Title = title;
        decimal highest = points.Select(static point => point.Value ?? 0m).DefaultIfEmpty(0m).Max();
        string noValue = formatter.Format(TextKey.CHART_NO_VALUE);
        Bars.Clear();
        foreach (ChartPoint point in points)
        {
            string text = point.Value is { } value ? format(value) : noValue;
            double height = point.Value is { } shown && highest > 0m ? (double)(shown / highest) * PlotHeight : 0d;
            Bars.Add(new ChartBar(point.Date, text, height, point.Value is null, formatter.Format(TextKey.CHART_BAR_NAME, point.Date, text)));
        }

        AxisTopText = format(highest);
        AxisBottomText = format(0m);
        int missing = points.Count(static point => point.Value is null);
        HasMissing = missing > 0;
        MissingText = formatter.Format(TextKey.CHART_MISSING, formatter.Count(missing));
        Summary = Summarize(title, points, format);
    }

    /// <summary>
    /// Shows a series of times in seconds. Below one hour each value is m:ss. With a value of one hour or more, each value
    /// is h:mm:ss and the title says h:mm:ss, so that the title agrees with each value.
    /// </summary>
    /// <param name="points">The times in seconds, the oldest workout first.</param>
    public void ShowTime(IReadOnlyList<ChartPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        bool hours = points.Any(static point => point.Value >= SECONDS_PER_HOUR);
        Show(
            formatter.Format(hours ? TextKey.CHART_TIME_HOURS : TextKey.CHART_TIME),
            points,
            value => hours ? formatter.DurationWithHours(TimeSpan.FromSeconds((double)value)) : formatter.Duration(TimeSpan.FromSeconds((double)value)));
    }

    private string Summarize(string title, IReadOnlyList<ChartPoint> points, Func<decimal, string> format)
    {
        List<(string Date, decimal Value)> values = [.. points.Where(static point => point.Value is not null).Select(static point => (point.Date, point.Value!.Value))];
        if (values.Count == 0)
        {
            return formatter.Format(TextKey.CHART_NO_VALUES);
        }

        (string lowestDate, decimal lowest) = values.MinBy(static value => value.Value);
        (string highestDate, decimal highest) = values.MaxBy(static value => value.Value);
        return formatter.Format(
            TextKey.CHART_SUMMARY,
            title,
            formatter.Count(points.Count),
            format(lowest),
            lowestDate,
            format(highest),
            highestDate,
            format(values[^1].Value));
    }
}
