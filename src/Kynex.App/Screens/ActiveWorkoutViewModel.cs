using System;
using System.Threading.Tasks;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>The active workout: activities, sets, rest and the session actions.</summary>
/// <param name="context">The screen context.</param>
/// <param name="sessionId">The open session.</param>
internal sealed class ActiveWorkoutViewModel(ScreenContext context, Guid sessionId) : Screen(context)
{
    /// <summary>Gets the session.</summary>
    public Guid SessionId { get; } = sessionId;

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
