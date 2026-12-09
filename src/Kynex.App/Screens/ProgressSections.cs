using System.Collections.Generic;

namespace Kynex.App.Screens;

/// <summary>
/// The sections of the Progress tab, from the top down. The view shows them in a list that builds only the sections on
/// the screen, so Progress opens without building the sections below the fold (AC-039). Each section has its own
/// template in the view.
/// </summary>
internal static class ProgressSections
{
    /// <summary>Gives the sections of a Progress screen, in the order of the screen.</summary>
    /// <param name="screen">The Progress screen.</param>
    /// <returns>The sections.</returns>
    public static IReadOnlyList<object> Of(ProgressViewModel screen)
    {
        return
        [
            new ProgressTopSection(screen),
            new ProgressSummarySection(screen),
            new ProgressStrengthSection(screen),
            new ProgressRecordsSection(screen),
            new ProgressMusclesSection(screen),
            new ProgressMuscleTrendSection(screen),
            new ProgressCardioSection(screen),
            new ProgressZonesSection(screen),
            new ProgressEditZonesSection(screen),
        ];
    }
}
