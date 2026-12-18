namespace Kynex.Core.Training;

/// <summary>The cues of a host without alerts: each cue does nothing.</summary>
public sealed class NoTimerCues : ITimerCues
{
    private NoTimerCues()
    {
    }

    /// <summary>Gets the one instance.</summary>
    public static NoTimerCues Instance { get; } = new();

    /// <inheritdoc/>
    public void LeadInTick(int secondsLeft)
    {
    }

    /// <inheritdoc/>
    public void CountdownTick(int secondsLeft)
    {
    }

    /// <inheritdoc/>
    public void Finished()
    {
    }

    /// <inheritdoc/>
    public void RestFinished()
    {
    }
}
