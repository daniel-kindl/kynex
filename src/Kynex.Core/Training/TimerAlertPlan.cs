namespace Kynex.Core.Training;

/// <summary>What a cue does: the setting of the user capped by the ringer mode of the phone.</summary>
/// <param name="Vibrate">True when the cue vibrates.</param>
/// <param name="Sound">True when the cue plays a sound.</param>
public sealed record TimerAlertPlan(bool Vibrate, bool Sound)
{
    /// <summary>Resolves a cue. The setting never gives more than the ringer mode allows.</summary>
    /// <param name="mode">The setting of the user.</param>
    /// <param name="ringer">The ringer mode of the phone.</param>
    /// <returns>The plan of the cue.</returns>
    public static TimerAlertPlan For(TimerAlertMode mode, RingerState ringer)
    {
        return mode == TimerAlertMode.Off || ringer == RingerState.Silent
            ? new TimerAlertPlan(Vibrate: false, Sound: false)
            : new TimerAlertPlan(Vibrate: true, Sound: mode == TimerAlertMode.SoundAndVibration && ringer == RingerState.Normal);
    }
}
