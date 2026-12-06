namespace Kynex.Core.Updates;

/// <summary>Posts the optional system notification about a new version (R-045). Opening it shows the update screen.</summary>
public interface IUpdateNotifier
{
    /// <summary>Posts the notification for a candidate.</summary>
    /// <param name="candidate">The candidate.</param>
    void ShowAvailable(UpdateCandidate candidate);
}
