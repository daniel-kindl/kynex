using System;
using System.Collections.Generic;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>The cardio part of the active workout.</summary>
internal sealed partial class ActiveWorkoutViewModel
{
    private static IEnumerable<ExerciseChoice> CardioOptions()
    {
        return [];
    }

    private static string CardioDetail(SessionActivity activity)
    {
        _ = activity;
        return string.Empty;
    }

    private string CardioName(CardioType type)
    {
        return Context.Formatter.Format(type switch
        {
            CardioType.IndoorCycling => TextKey.CARDIO_INDOOR_CYCLING,
            CardioType.Running => TextKey.CARDIO_RUNNING,
            CardioType.Walking => TextKey.CARDIO_WALKING,
            CardioType.GenericCardio => TextKey.CARDIO_GENERIC,
            _ => TextKey.CARDIO_GENERIC,
        });
    }

    private static void ReloadCardio()
    {
    }

    private static void TickCardio(WorkoutSession session, DateTimeOffset now)
    {
        _ = session;
        _ = now;
    }
}
