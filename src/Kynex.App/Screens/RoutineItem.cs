using System;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A routine in the Workouts list, or a routine that the weekly schedule plans for today.</summary>
/// <param name="RoutineId">The routine.</param>
/// <param name="Name">The name that the user gave.</param>
/// <param name="Detail">The number of exercises, as text.</param>
/// <param name="StartCommand">Starts a workout from the routine.</param>
/// <param name="EditName">The accessible name of the edit action, or null when the row has no edit action.</param>
/// <param name="EditCommand">Opens the routine in the editor, or null when the row has no edit action.</param>
internal sealed record RoutineItem(Guid RoutineId, string Name, string Detail, AsyncCommand StartCommand, string? EditName = null, AsyncCommand? EditCommand = null);
