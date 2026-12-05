using System;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A routine in the Workouts list.</summary>
/// <param name="RoutineId">The routine.</param>
/// <param name="Name">The name that the user gave.</param>
/// <param name="Detail">The number of exercises, as text.</param>
/// <param name="StartCommand">Starts a workout from the routine.</param>
internal sealed record RoutineItem(Guid RoutineId, string Name, string Detail, AsyncCommand StartCommand);
