using System;
using System.Collections.Generic;

namespace Kynex.Core.Training;

/// <summary>The workouts that started on one local date, the newest start first.</summary>
/// <param name="Date">The local date of the start.</param>
/// <param name="Workouts">The workouts, the newest start first.</param>
public sealed record WorkoutDay(DateOnly Date, IReadOnlyList<WorkoutSummary> Workouts);
