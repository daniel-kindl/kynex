namespace Kynex.Core.Training;

/// <summary>The result of a catalog command.</summary>
/// <param name="Outcome">The outcome.</param>
/// <param name="Exercise">The exercise after the command, or null when the command found no exercise or failed.</param>
public sealed record CatalogCommandResult(CatalogCommandOutcome Outcome, ExerciseDefinition? Exercise);
