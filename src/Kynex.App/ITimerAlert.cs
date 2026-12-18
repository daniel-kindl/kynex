namespace Kynex.App;

/// <summary>
/// Tells the user that a timer ended, for example a rest, with a vibration and a short sound. The Android host
/// implements it.
/// </summary>
public interface ITimerAlert
{
    /// <summary>Vibrates and plays the sound once. The sound and the vibration follow the sound mode of the phone.</summary>
    void Play();
}
