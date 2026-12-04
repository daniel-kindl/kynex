using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.Training;

/// <summary>The number of repetitions in a set.</summary>
public sealed record Repetitions
{
    private const int MINIMUM = 1;

    private const int MAXIMUM = 1000;

    private Repetitions(int count)
    {
        Count = count;
    }

    /// <summary>Gets the number of repetitions.</summary>
    public int Count { get; }

    /// <summary>Creates a number of repetitions. A valid count is from 1 to 1000.</summary>
    /// <param name="count">The number of repetitions.</param>
    /// <param name="repetitions">The repetitions, or null when the count is not valid.</param>
    /// <returns>True when the count is valid.</returns>
    public static bool TryFromCount(int count, [NotNullWhen(true)] out Repetitions? repetitions)
    {
        repetitions = count is >= MINIMUM and <= MAXIMUM ? new Repetitions(count) : null;
        return repetitions is not null;
    }
}
