using System;
using System.Collections.Generic;

namespace Kynex.App.Views;

/// <summary>Selects round values for the value axis of a chart.</summary>
internal static class ChartScale
{
    private const int INTERVALS = 3;
    private const double DAY = 86400;

    /// <summary>The steps of a time axis in seconds, from one second to one day.</summary>
    private static readonly double[] s_timeSteps = [1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200, 14400, 21600, 43200, DAY];

    /// <summary>
    /// Gets round values with one step of 1, 2 or 5 times a power of ten between them. The first is at or below the lowest
    /// value and the last is at or above the highest. The step is at least 1, and no value is below zero.
    /// </summary>
    /// <param name="low">The lowest value to show, zero or more.</param>
    /// <param name="high">The highest value to show.</param>
    /// <returns>Two or more values, the lowest first.</returns>
    public static IReadOnlyList<double> Ticks(double low, double high)
    {
        return Enclose(low, high, Step((high - low) / INTERVALS));
    }

    /// <summary>Gets values as <see cref="Ticks"/> does, with a step that is round on a clock, such as 15 s or 10 min.</summary>
    /// <param name="low">The lowest time to show in seconds, zero or more.</param>
    /// <param name="high">The highest time to show in seconds.</param>
    /// <returns>Two or more times in seconds, the lowest first.</returns>
    public static IReadOnlyList<double> TimeTicks(double low, double high)
    {
        double least = (high - low) / INTERVALS;
        double step = least > DAY ? Math.Ceiling(least / DAY) * DAY : Array.Find(s_timeSteps, candidate => candidate >= least);
        return Enclose(low, high, step);
    }

    private static List<double> Enclose(double low, double high, double step)
    {
        double first = Math.Floor(low / step);
        double last = Math.Ceiling(high / step);
        if (last <= first)
        {
            // All values are equal and round. A step on each side keeps the line off the edge.
            first = Math.Max(0, first - 1);
            last++;
        }

        List<double> ticks = [];
        for (double index = first; index <= last; index++)
        {
            ticks.Add(index * step);
        }

        return ticks;
    }

    private static double Step(double least)
    {
        if (least <= 1)
        {
            return 1;
        }

        double power = Math.Pow(10, Math.Floor(Math.Log10(least)));
        return (least / power) switch
        {
            <= 1 => power,
            <= 2 => 2 * power,
            <= 5 => 5 * power,
            _ => 10 * power,
        };
    }
}
