using System;
using System.Linq;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>Shared text about a session: its start and its size.</summary>
internal static class SessionText
{
    /// <summary>Gets the first start of a session.</summary>
    /// <param name="session">The session.</param>
    /// <returns>The UTC instant, or null for a draft.</returns>
    public static DateTimeOffset? StartedAt(WorkoutSession session)
    {
        return session.ActivePeriods.Count > 0 ? session.ActivePeriods[0].Start : null;
    }

    /// <summary>Gets the number of exercises and sets of a session, as text.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="session">The session.</param>
    /// <returns>For example "Exercises: 2 · Sets: 6".</returns>
    public static string Size(ScreenContext context, WorkoutSession session)
    {
        int sets = session.Activities.Sum(static activity => activity.Sets.Count);
        return context.Formatter.Format(TextKey.SESSION_SIZE, context.Formatter.Count(session.Activities.Count), context.Formatter.Count(sets));
    }
}
