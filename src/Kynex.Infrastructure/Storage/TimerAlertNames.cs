using Kynex.Core.Training;

namespace Kynex.Infrastructure.Storage;

/// <summary>The stored and backed up names of the setting Timer alerts. A name never changes, so a file of an older build reads right.</summary>
internal static class TimerAlertNames
{
    private const string SOUND_AND_VIBRATION = "sound-and-vibration";
    private const string VIBRATION = "vibration";
    private const string OFF = "off";

    /// <summary>Gives the name of a setting.</summary>
    /// <param name="mode">The setting.</param>
    /// <returns>The name.</returns>
    public static string Name(TimerAlertMode mode)
    {
        return mode switch
        {
            TimerAlertMode.Vibration => VIBRATION,
            TimerAlertMode.Off => OFF,
            TimerAlertMode.SoundAndVibration => SOUND_AND_VIBRATION,
            _ => SOUND_AND_VIBRATION,
        };
    }

    /// <summary>Reads the name of a setting.</summary>
    /// <param name="name">The name.</param>
    /// <returns>The setting, or null when the name is not one of the three.</returns>
    public static TimerAlertMode? Parse(string name)
    {
        return name switch
        {
            SOUND_AND_VIBRATION => TimerAlertMode.SoundAndVibration,
            VIBRATION => TimerAlertMode.Vibration,
            OFF => TimerAlertMode.Off,
            _ => null,
        };
    }
}
