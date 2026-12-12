namespace Kynex.Core.Training;

/// <summary>An activity of a finished workout, as a History row names it: a strength exercise or a cardio kind.</summary>
/// <param name="ExerciseName">The name of the exercise as the user saw it, or null for a cardio activity.</param>
/// <param name="CardioType">The cardio kind, or null for a strength activity.</param>
public sealed record SummaryActivity(string? ExerciseName, CardioType? CardioType);
