using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The recording state of the active workout: each gap in which Kynex did not record (R14, invariant 5), and a line
/// when the user blocked the workout notification.
/// </summary>
/// <param name="context">The screen context.</param>
internal sealed class RecordingPanel(ScreenContext context) : ObservableObject
{
    private long _seenRevision;

    /// <summary>Gets the text of each gap, in time order.</summary>
    public ObservableCollection<string> Gaps { get; } = [];

    /// <summary>Gets a value indicating whether the workout has a gap.</summary>
    public bool HasGaps => Gaps.Count > 0;

    /// <summary>Gets a value indicating whether the user blocked the workout notification.</summary>
    public bool IsNotificationBlocked
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>
    /// Gets a value indicating whether another surface changed a session after the screen noted the revision, for
    /// example a pause from the notification.
    /// </summary>
    public bool HasOutsideChange => context.Services.Sessions.Revision != _seenRevision;

    /// <summary>
    /// Gets a value indicating whether a question holds the recording back. The recording of an unfinished workout
    /// writes the interruption and connects the sensor, so it starts only after the user cancels (R14).
    /// </summary>
    public bool IsHeld { get; private set; }

    /// <summary>Holds the recording back until the user answers the question that shows next.</summary>
    public void HoldUntilAnswer()
    {
        IsHeld = true;
    }

    /// <summary>The user confirmed the question. The end command stops the recording, so nothing records here.</summary>
    public void Drop()
    {
        IsHeld = false;
    }

    /// <summary>The user cancelled the question. When it held the recording back, the open session records now.</summary>
    /// <param name="sessionId">The session that the screen shows.</param>
    /// <returns>A task that completes when the panel shows the recording.</returns>
    public Task ReleaseAsync(Guid sessionId)
    {
        if (!IsHeld)
        {
            return Task.CompletedTask;
        }

        IsHeld = false;
        return SyncAsync(sessionId);
    }

    /// <summary>Starts <see cref="ReleaseAsync"/> and returns at once, for the back action.</summary>
    /// <param name="sessionId">The session that the screen shows.</param>
    public void Release(Guid sessionId)
    {
        Detached.Run(ReleaseAsync(sessionId));
    }

    /// <summary>Notes the revision that the screen shows. A read of the session calls it before it reads.</summary>
    public void SeeRevision()
    {
        _seenRevision = context.Services.Sessions.Revision;
    }

    /// <summary>
    /// Records the open session, then reads its gaps and the notification state. A store failure here never stops the
    /// workout.
    /// </summary>
    /// <param name="sessionId">The session that the screen shows.</param>
    /// <returns>A task that completes when the panel shows the recording.</returns>
    public async Task SyncAsync(Guid sessionId)
    {
        try
        {
            await context.Services.Recording.SyncAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            // The workout goes on. The next session change syncs again.
        }

        await LoadAsync(sessionId).ConfigureAwait(true);
    }

    /// <summary>
    /// Starts a read of the session when another surface changed it. The screen calls it once a second, on the UI
    /// thread, so a pause from the notification shows within a second.
    /// </summary>
    /// <param name="reload">Reads the session again. It notes the revision before it reads.</param>
    public void ApplyOutsideChange(Func<Task> reload)
    {
        ArgumentNullException.ThrowIfNull(reload);
        if (HasOutsideChange)
        {
            Detached.Run(reload());
        }
    }

    /// <summary>Completes the session after the user confirmed. The recording stops first.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The result of the command.</returns>
    public Task<SessionCommandResult> FinishAsync(Guid sessionId)
    {
        return context.Services.Recording.FinishAsync(sessionId, ScreenContext.NoCancel);
    }

    /// <summary>Discards the session after the user confirmed. The recording stops first.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The result of the command.</returns>
    public Task<SessionCommandResult> DiscardAsync(Guid sessionId)
    {
        return context.Services.Recording.DiscardAsync(sessionId, ScreenContext.NoCancel);
    }

    /// <summary>
    /// Reads the notification state again. The screen calls it once a second, so the line goes and the notification
    /// shows soon after the user allows notifications in the system settings.
    /// </summary>
    public void RefreshNotificationState()
    {
        bool blocked = context.Services.Recording.IsNotificationBlocked;
        if (IsNotificationBlocked && !blocked)
        {
            // Android posted no notification while the user blocked it. A sync shows it now.
            context.Services.Recording.SyncLater();
        }

        IsNotificationBlocked = blocked;
    }

    /// <summary>Reads the gaps of a session and the notification state.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>A task that completes when the panel shows them.</returns>
    public async Task LoadAsync(Guid sessionId)
    {
        RefreshNotificationState();
        IReadOnlyList<HeartRateEntry> ledger;
        try
        {
            ledger = await context.Services.HeartRate.ReadLedgerAsync(sessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            // The gaps stay as they were. The ledger keeps them, so the next activation shows them.
            return;
        }

        Gaps.Clear();
        foreach (string gap in HeartRateInterruption.Find(ledger).Select(Describe))
        {
            Gaps.Add(gap);
        }

        OnPropertyChanged(nameof(HasGaps));
    }

    private string Describe(HeartRateInterruption gap)
    {
        return context.Formatter.Format(
            TextKey.HEART_RATE_GAP,
            context.Formatter.TimeOfDay(gap.From, context.TimeZone),
            context.Formatter.TimeOfDay(gap.To, context.TimeZone));
    }
}
