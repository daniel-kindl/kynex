using System.Collections.Generic;
using Kynex.Core.Recording;

namespace Kynex.Tests;

/// <summary>Collects each change that the recording makes to the keep-screen-on state.</summary>
internal sealed class FakeScreenWake : IScreenWake
{
    private readonly System.Threading.Lock _gate = new();
    private readonly List<bool> _changes = [];

    public IReadOnlyList<bool> Changes
    {
        get
        {
            lock (_gate)
            {
                return [.. _changes];
            }
        }
    }

    public void KeepOn(bool keepOn)
    {
        lock (_gate)
        {
            _changes.Add(keepOn);
        }
    }
}
