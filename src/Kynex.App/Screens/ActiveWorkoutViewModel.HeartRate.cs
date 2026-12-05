using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>The heart rate of the active workout: the capture runs while the workout is open (R-015, R-017).</summary>
internal sealed partial class ActiveWorkoutViewModel
{
    /// <summary>Gets the heart rate.</summary>
    public HeartRatePanel HeartRate { get; }

    /// <summary>Gets the command that opens the sensor screen.</summary>
    public AsyncCommand OpenSensorsCommand { get; }
}
