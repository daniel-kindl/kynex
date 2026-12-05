using System;

namespace Kynex.Core.Training;

/// <summary>Reports a session change that the store committed.</summary>
/// <param name="session">The session after the change.</param>
public sealed class SessionChangedEventArgs(WorkoutSession session) : EventArgs
{
    /// <summary>Gets the session after the change.</summary>
    public WorkoutSession Session { get; } = session ?? throw new ArgumentNullException(nameof(session));
}
