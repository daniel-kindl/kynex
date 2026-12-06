using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>The status text for the outcome of a routine command.</summary>
internal static class RoutineStatus
{
    /// <summary>Gives the text for the outcome of a routine command, or null when the store applied it.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="outcome">The outcome.</param>
    /// <returns>The status text, or null.</returns>
    public static string? For(ScreenContext context, RoutineCommandOutcome outcome)
    {
        System.ArgumentNullException.ThrowIfNull(context);
        return outcome switch
        {
            RoutineCommandOutcome.Applied => null,
            RoutineCommandOutcome.StoreFailed => context.Formatter.Format(TextKey.STATUS_SAVE_FAILED),
            RoutineCommandOutcome.Scheduled => context.Formatter.Format(TextKey.ROUTINE_SCHEDULED),
            RoutineCommandOutcome.NotFound
                or RoutineCommandOutcome.UnknownActivity
                or RoutineCommandOutcome.DuplicateIdentifier
                or RoutineCommandOutcome.FormMismatch
                or RoutineCommandOutcome.InvalidPosition
                or RoutineCommandOutcome.UnknownExercise
                or RoutineCommandOutcome.ArchivedExercise
                or RoutineCommandOutcome.UnknownSession
                or RoutineCommandOutcome.InvalidState => context.Formatter.Format(TextKey.STATUS_ROUTINE_NOT_APPLIED),
            _ => context.Formatter.Format(TextKey.STATUS_ROUTINE_NOT_APPLIED),
        };
    }
}
