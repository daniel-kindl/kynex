using System;
using System.Collections.Generic;

namespace Kynex.App.Views;

/// <summary>Selects round values for the value axis of a chart.</summary>
internal static class ChartScale
{
    private const int INTERVALS = 3;

    /// <summary>
    /// Gets round values with one step of 1, 2 or 5 times a power of ten between them. The first is at or below the lowest
    /// value and the last is at or above the highest. The step is at least 1, and no value is below zero.
    /// </summary>
    /// <param name="low">The lowest value to show, zero or more.</param>
    /// <param name="high">The highest value to show.</param>
    /// <returns>Two or more values, the lowest first.</returns>
    public static IReadOnlyList<double> Ticks(double low, double high)
    {
        double step = Step((high - low) / INTERVALS);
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
