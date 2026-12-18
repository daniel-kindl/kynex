using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>The heart rate of the active workout: the capture runs while the workout is open (R13, R15).</summary>
internal sealed partial class ActiveWorkoutViewModel
{
    /// <summary>Gets the heart rate.</summary>
    public HeartRatePanel HeartRate { get; }

    /// <summary>Gets the zone, the trend and the change since the set of the heart rate.</summary>
    public LiveHeartRate Live { get; }

    /// <summary>Gets the command that opens the sensor screen.</summary>
    public AsyncCommand OpenSensorsCommand { get; }
}
