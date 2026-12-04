namespace Kynex.Core.Training;

/// <summary>The result of a routine command.</summary>
/// <param name="Outcome">The outcome.</param>
/// <param name="Routine">The routine after the command, or null when the command has no routine to report.</param>
public sealed record RoutineCommandResult(RoutineCommandOutcome Outcome, Routine? Routine);
