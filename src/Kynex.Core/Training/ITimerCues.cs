namespace Kynex.Core.Training;

/// <summary>
/// The signals of the timers of a workout: the lead-in and the end of a timed set, and the end of a rest. The timers call
/// it and know nothing of sound or vibration, so a host plugs the platform alerts in here. The default is
/// <see cref="NoTimerCues"/>. The rest-end alert of the host (ITimerAlert.Play) folds into this seam as one adapter
/// whose <see cref="Finished"/> and <see cref="RestFinished"/> call it.
/// </summary>
public interface ITimerCues
{
    /// <summary>Signals each whole second of the lead-in before a timed set, from its length down to one.</summary>
    /// <param name="secondsLeft">The whole seconds that are left, rounded up.</param>
    void LeadInTick(int secondsLeft);

    /// <summary>Signals the last three seconds before the target of a timed set: three, two and one.</summary>
    /// <param name="secondsLeft">The whole seconds that are left, rounded up.</param>
    void CountdownTick(int secondsLeft);

    /// <summary>Signals that a timed set reached its target. It comes once, also when the set counts on past the target.</summary>
    void Finished();

    /// <summary>Signals that the rest after a set is over.</summary>
    void RestFinished();
}
