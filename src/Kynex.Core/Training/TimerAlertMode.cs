namespace Kynex.Core.Training;

/// <summary>How Kynex tells the user that a timed set or a rest ends: Settings, Training, Timer alerts.</summary>
public enum TimerAlertMode
{
    /// <summary>Ticks, a vibration and a tone, as far as the ringer mode of the phone allows. This is the default.</summary>
    SoundAndVibration = 0,

    /// <summary>Ticks and a vibration, never a sound.</summary>
    Vibration = 1,

    /// <summary>No alert.</summary>
    Off = 2,
}
