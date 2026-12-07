using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>Tells whether a workout is open. A test can open it only for a given call.</summary>
internal sealed class FakeOpenWorkoutProbe : IOpenWorkoutProbe
{
    public bool IsOpen { get; set; }

    public int Calls { get; private set; }

    /// <summary>Gets or sets the call (1-based) from which the workout is open, or null to use <see cref="IsOpen"/>.</summary>
    public int? OpenFromCall { get; set; }

    public Task<bool> HasOpenWorkoutAsync(CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(OpenFromCall is { } call ? Calls >= call : IsOpen);
    }
}
