using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>Tells the updater whether a workout is open, so an install never ends a workout.</summary>
public interface IOpenWorkoutProbe
{
    /// <summary>Reads whether a workout is active or paused.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>True when a workout is open.</returns>
    Task<bool> IsWorkoutOpenAsync(CancellationToken cancellationToken);
}
