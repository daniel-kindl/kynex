using System.Collections.Generic;
using System.Globalization;
using Kynex.Core.Training;

namespace Kynex.App.Tests.Support;

/// <summary>Writes each cue of the timers as text, so that a test can compare the sequence.</summary>
internal sealed class RecordingTimerCues : ITimerCues
{
    public List<string> Calls { get; } = [];

    public void LeadInTick(int secondsLeft)
    {
        Calls.Add("lead" + secondsLeft.ToString(CultureInfo.InvariantCulture));
    }

    public void CountdownTick(int secondsLeft)
    {
        Calls.Add("count" + secondsLeft.ToString(CultureInfo.InvariantCulture));
    }

    public void Finished()
    {
        Calls.Add("finished");
    }

    public void RestFinished()
    {
        Calls.Add("rest");
    }
}
