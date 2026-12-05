using System.Threading.Tasks;

namespace Kynex.App.Screens;

/// <summary>
/// The recording of the active workout (R-018 to R-020): its gaps, the notification state, and a change that the
/// notification made, such as a pause.
/// </summary>
internal sealed partial class ActiveWorkoutViewModel
{
    /// <summary>Gets the recording state: the gaps and the notification line.</summary>
    public RecordingPanel Recording { get; }

    /// <summary>
    /// Gets a value indicating whether another surface changed a session after this screen read it, for example a
    /// pause from the notification.
    /// </summary>
    public bool HasOutsideChange => Recording.HasOutsideChange;

    /// <summary>Reads the session again after a change from another surface. <see cref="Tick"/> calls it.</summary>
    /// <returns>A task that completes when the screen shows the session as it is.</returns>
    public Task ApplyOutsideChangeAsync()
    {
        return ReloadAsync(prefill: false);
    }

    /// <summary>Opens the question to finish, as Finish does.</summary>
    /// <returns>A task that completes when the question shows.</returns>
    public Task AskFinishAsync()
    {
        return AskFinishCoreAsync();
    }

    /// <summary>Opens the question to discard, as Discard does.</summary>
    /// <returns>A task that completes when the question shows.</returns>
    public Task AskDiscardAsync()
    {
        return AskDiscardCoreAsync();
    }

    /// <summary>
    /// Records the open session and reads its gaps. A store failure here never stops the workout: the heart rate panel
    /// then shows why the heart rate is unavailable.
    /// </summary>
    /// <returns>A task that completes when the screen shows the recording.</returns>
    private async Task SyncRecordingAsync()
    {
        await Recording.SyncAsync(SessionId).ConfigureAwait(true);
        HeartRate.Refresh();
    }
}
