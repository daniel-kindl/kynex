using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>Tells the updater whether a workout is active or paused (R-049).</summary>
public interface IOpenWorkoutProbe
{
    /// <summary>Tells whether a workout is active or paused.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>True when a workout is open.</returns>
    Task<bool> HasOpenWorkoutAsync(CancellationToken cancellationToken);
}
