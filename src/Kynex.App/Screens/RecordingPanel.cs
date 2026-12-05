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
/// The recording state of the active workout: each gap in which Kynex did not record (AC-020, invariant 5), and a line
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

    /// <summary>Reads the gaps of a session and the notification state.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>A task that completes when the panel shows them.</returns>
    public async Task LoadAsync(Guid sessionId)
    {
        IsNotificationBlocked = context.Services.Recording.IsNotificationBlocked;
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
