using Android.Content;
using Kynex.Core.Recording;
using Kynex.Core.Training;

namespace Kynex.Android.Platform;

/// <summary>The workout notification of the recording service. The foreground service comes in a later step.</summary>
/// <param name="context">The application context.</param>
internal sealed class RecordingNotification(Context context) : IWorkoutNotificationController
{
    private readonly Context _context = context;

    /// <inheritdoc/>
    public bool IsBlocked => false;

    /// <inheritdoc/>
    public void Show(WorkoutSession session)
    {
        _ = _context;
        _ = session;
    }

    /// <inheritdoc/>
    public void Hide()
    {
    }
}
