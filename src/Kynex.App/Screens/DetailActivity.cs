using System.Collections.Generic;

namespace Kynex.App.Screens;

/// <summary>An activity of a finished workout, read-only.</summary>
/// <param name="Name">The exercise name or the cardio kind.</param>
/// <param name="Lines">The sets, or the cardio values.</param>
internal sealed record DetailActivity(string Name, IReadOnlyList<DetailLine> Lines);
