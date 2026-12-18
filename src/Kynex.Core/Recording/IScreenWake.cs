namespace Kynex.Core.Recording;

/// <summary>
/// Keeps the screen of the platform on while a workout is active, so it does not dim or lock between sets. On Android,
/// it is the keep-screen-on flag of the window that shows Kynex: it holds only while Kynex shows.
/// </summary>
public interface IScreenWake
{
    /// <summary>Keeps the screen on, or lets it turn off again after the timeout of the system.</summary>
    /// <param name="keepOn">True while the open session is active.</param>
    void KeepOn(bool keepOn);
}
