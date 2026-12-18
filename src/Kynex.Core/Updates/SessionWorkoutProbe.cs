using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.Updates;

/// <summary>Reads the open workout from the store.</summary>
/// <param name="sessions">The workout session commands.</param>
public sealed class SessionWorkoutProbe(WorkoutSessionCommands sessions) : IOpenWorkoutProbe
{
    private readonly WorkoutSessionCommands _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));

    /// <inheritdoc/>
    public async Task<bool> IsWorkoutOpenAsync(CancellationToken cancellationToken)
    {
        return await _sessions.FindOpenAsync(cancellationToken).ConfigureAwait(false) is not null;
    }
}
