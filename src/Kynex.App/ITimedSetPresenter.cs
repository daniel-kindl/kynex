using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.App;

/// <summary>What the screen that shows the timed set learns from <see cref="TimedSetRunner"/>. The runner works without one.</summary>
internal interface ITimedSetPresenter
{
    /// <summary>Tells the screen that the state of the timer changed.</summary>
    void TimerChanged();

    /// <summary>Tells the screen that the store starts to save the set.</summary>
    /// <param name="setNumber">The number of the set.</param>
    void SaveStarted(int setNumber);

    /// <summary>Tells the screen that the store answered, and the timer is idle again.</summary>
    /// <param name="outcome">The outcome of the save.</param>
    /// <param name="seconds">The measured time of the set.</param>
    /// <returns>A task that completes when the screen shows the result.</returns>
    Task SaveFinishedAsync(SessionCommandOutcome outcome, int seconds);
}
