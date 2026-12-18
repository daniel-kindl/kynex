namespace Kynex.App.Tests.Support;

/// <summary>Counts the rest alerts.</summary>
internal sealed class FakeRestAlert : IRestAlert
{
    public int Plays { get; private set; }

    public void Play()
    {
        Plays++;
    }
}
