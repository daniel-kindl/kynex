using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>An activity of a finished workout, read-only.</summary>
/// <param name="Name">The exercise name or the cardio kind.</param>
/// <param name="Lines">The sets, or the cardio values.</param>
/// <param name="OpenHelp">What a screen reader says about the name.</param>
/// <param name="OpenCommand">Opens the page of the exercise or the cardio type (R11).</param>
internal sealed record DetailActivity(string Name, IReadOnlyList<DetailLine> Lines, string OpenHelp, AsyncCommand OpenCommand)
{
    /// <summary>Gets a strength activity with its sets. Its name opens the page of the exercise (R11).</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="activity">The strength activity.</param>
    /// <param name="unit">The weight unit.</param>
    /// <param name="opened">Tells the screen that the user opens the page.</param>
    /// <returns>The activity.</returns>
    public static DetailActivity OfStrength(ScreenContext context, SessionActivity activity, WeightUnit unit, Action opened)
    {
        ExerciseSnapshot exercise = activity.Exercise!;
        AsyncCommand open = new(() =>
        {
            opened();
            return context.Navigator.ShowExerciseAsync(exercise);
        });
        return new DetailActivity(
            context.Formatter.ExerciseName(exercise),
            [.. activity.Sets.Select((set, index) => new DetailLine(SessionText.SetNumber(context, set, index + 1), context.Formatter.SetValues(set.Measurement, unit)))],
            context.Formatter.Format(TextKey.EXERCISE_OPEN_HELP),
            open);
    }
}
