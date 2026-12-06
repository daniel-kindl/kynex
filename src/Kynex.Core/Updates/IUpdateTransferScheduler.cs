namespace Kynex.Core.Updates;

/// <summary>
/// Runs the download in the background after the user asked for it (UPD-001 step 5). On Android 16 the host schedules a
/// user-initiated data transfer job that calls <see cref="UpdateCenter.RunTransferAsync"/>.
/// </summary>
public interface IUpdateTransferScheduler
{
    /// <summary>Schedules the transfer. The host shows its progress and a cancel action.</summary>
    /// <param name="estimatedBytes">The bytes that the transfer reads at most.</param>
    /// <returns>True when the transfer is scheduled.</returns>
    bool Schedule(long estimatedBytes);

    /// <summary>Cancels a scheduled or running transfer.</summary>
    void Cancel();
}
