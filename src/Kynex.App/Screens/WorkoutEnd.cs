namespace Kynex.App.Screens;

/// <summary>How the user wants to end an open workout. The app always asks first (AC-019).</summary>
internal enum WorkoutEnd
{
    /// <summary>Finish the workout and keep it in History.</summary>
    Finish = 0,

    /// <summary>Discard the workout.</summary>
    Discard = 1,
}
