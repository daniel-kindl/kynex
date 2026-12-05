using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>An exercise or a cardio kind that the user can add to the workout.</summary>
/// <param name="Name">The name.</param>
/// <param name="Detail">What a set records, or the kind of activity.</param>
/// <param name="AccessibleName">The text that a screen reader reads, such as "Add Back squat".</param>
/// <param name="PickCommand">Adds the activity.</param>
internal sealed record ExerciseChoice(string Name, string Detail, string AccessibleName, AsyncCommand PickCommand);
