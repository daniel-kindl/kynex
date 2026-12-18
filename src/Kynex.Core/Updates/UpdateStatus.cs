namespace Kynex.Core.Updates;

/// <summary>What the updater shows now.</summary>
/// <param name="Phase">The step.</param>
/// <param name="Offer">The offered release, or null.</param>
/// <param name="Progress">The share of the download that completed, from 0 to 1.</param>
/// <param name="Problem">Why the last step did not complete.</param>
public sealed record UpdateStatus(UpdatePhase Phase, UpdateOffer? Offer, double Progress, UpdateProblem Problem)
{
    /// <summary>Gets the status before the first check.</summary>
    public static UpdateStatus Initial { get; } = new(UpdatePhase.Idle, Offer: null, Progress: 0, UpdateProblem.None);

    /// <summary>Gets a value indicating whether a release is offered and not yet with the installer.</summary>
    public bool HasOffer => Phase is UpdatePhase.Available && Offer is not null;
}
