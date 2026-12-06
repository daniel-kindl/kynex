using System.Threading.Tasks;
using Android.Content;

namespace Kynex.Android.Platform;

/// <summary>
/// The Cancel action of the download notification (plan D11). It cancels only the update download and removes its
/// partial file. A workout that records goes on. Another app cannot send it, because it is not exported.
/// </summary>
[BroadcastReceiver(Name = "dev.danielkindl.kynex.UpdateCancelReceiver", Exported = false)]
public sealed class UpdateCancelReceiver : BroadcastReceiver
{
    /// <summary>Cancels the download in the background and keeps the receiver alive until the cancel ends.</summary>
    /// <param name="context">The context.</param>
    /// <param name="intent">The intent of the action.</param>
    public override void OnReceive(Context? context, Intent? intent)
    {
        PendingResult? pending = GoAsync();
        _ = CancelAsync(pending);
    }

    private static async Task CancelAsync(PendingResult? pending)
    {
        try
        {
            await UpdateHost.CancelAsync().ConfigureAwait(false);
        }
        finally
        {
            pending?.Finish();
        }
    }
}
