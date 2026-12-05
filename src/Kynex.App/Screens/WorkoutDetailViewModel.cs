using System;
using System.Threading.Tasks;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>The read-only detail of a finished workout, or its summary right after Finish.</summary>
/// <param name="context">The screen context.</param>
/// <param name="sessionId">The finished session.</param>
/// <param name="isSummary">True for the summary after Finish.</param>
internal sealed class WorkoutDetailViewModel(ScreenContext context, Guid sessionId, bool isSummary) : Screen(context)
{
    /// <summary>Gets the session.</summary>
    public Guid SessionId { get; } = sessionId;

    /// <summary>Gets a value indicating whether the screen is the summary after Finish.</summary>
    public bool IsSummary { get; } = isSummary;

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        try
        {
            _ = await Context.Services.Sessions.FindAsync(SessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
        }
    }
}
