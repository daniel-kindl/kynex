namespace Kynex.Core.Training;

/// <summary>The result of a session command.</summary>
/// <param name="Outcome">The outcome.</param>
/// <param name="Session">The session after the command, or null when the command found no session or failed.</param>
public sealed record SessionCommandResult(SessionCommandOutcome Outcome, WorkoutSession? Session);
