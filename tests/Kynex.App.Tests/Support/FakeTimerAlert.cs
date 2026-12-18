namespace Kynex.App.Tests.Support;

/// <summary>Counts the timer alerts.</summary>
internal sealed class FakeTimerAlert : ITimerAlert
{
    public int Plays { get; private set; }

    public void Play()
    {
        Plays++;
    }
}
