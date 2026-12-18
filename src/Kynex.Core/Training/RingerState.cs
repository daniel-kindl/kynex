namespace Kynex.Core.Training;

/// <summary>The ringer mode of the phone, as far as the alerts of the timers care.</summary>
public enum RingerState
{
    /// <summary>Sound and vibration are allowed.</summary>
    Normal = 0,

    /// <summary>Only vibration is allowed.</summary>
    Vibrate = 1,

    /// <summary>Neither sound nor vibration is allowed. Android drops the vibration of a notification in this mode.</summary>
    Silent = 2,
}
