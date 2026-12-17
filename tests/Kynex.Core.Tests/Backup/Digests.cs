using Kynex.Core.Backup;

namespace Kynex.Core.Tests.Backup;

internal static class Digests
{
    public static HistoryDigest Empty { get; } = new([], [], [], [], Settings: null);

    public static HistoryDigest With(WorkoutDigest workout)
    {
        return Empty with { Workouts = [workout] };
    }
}
