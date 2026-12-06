using System.Collections.Generic;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

internal sealed class FakeUpdateNotifier : IUpdateNotifier
{
    public List<string> Shown { get; } = [];

    public int AccessRequests { get; private set; }

    public void RequestAccess()
    {
        AccessRequests++;
    }

    public void ShowAvailable(UpdateCandidate candidate)
    {
        Shown.Add(candidate.Manifest.Tag);
    }
}
