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

    /// <summary>Gets a value indicating whether the zone strip shows: the zone bar, or the reason for no zone.</summary>
    public bool ShowsZoneStrip => ShowsZoneBar || ShowsZoneReason;

    /// <summary>Gets a value indicating whether the strip shows the zone bar with the live zone.</summary>
    public bool ShowsZoneBar
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowsZoneStrip));
            }
        }
    }

    /// <summary>Gets a value indicating whether the strip shows why the sensor gives no value.</summary>
    public bool ShowsZoneReason
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowsZoneStrip));
            }
        }
    }

    /// <summary>
    /// Decides what the strip under the header shows. Only a strength workout that runs has a strip: a pause, a cardio
    /// activity and a workout without a sensor hide it. A live value shows its zone. A sensor without a value shows the
    /// reason and no zone (R15).
    /// </summary>
    private void RefreshZoneStrip()
    {
        bool eligible = IsStrengthSelected && !IsPaused;
        ShowsZoneBar = eligible && HeartRate.IsLive && Live.HasZone;
        ShowsZoneReason = eligible && HeartRate.HasProblem;
    }
}
