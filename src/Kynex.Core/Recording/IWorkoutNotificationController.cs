using Kynex.Core.Training;

namespace Kynex.Core.Recording;

/// <summary>
/// The workout notification of the platform (R-018, R-019). On Android, it is the notification of the foreground
/// recording service: showing it keeps the service, and so the recording, alive while the screen is off.
/// </summary>
public interface IWorkoutNotificationController
{
    /// <summary>
    /// Gets a value indicating whether the user blocked the notifications of Kynex. The recording goes on, but the
    /// notification does not show, so pause and resume work only in the app.
    /// </summary>
    bool IsBlocked { get; }

    /// <summary>Shows the notification for an open session, or changes it to the state of the session.</summary>
    /// <param name="session">The open session.</param>
    void Show(WorkoutSession session);

    /// <summary>Hides the notification. No session is open.</summary>
    void Hide();
}
