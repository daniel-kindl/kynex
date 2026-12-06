using System.Collections.Generic;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

internal sealed class FakeTransferScheduler : IUpdateTransferScheduler
{
    public List<long> Scheduled { get; } = [];

    public int Cancels { get; private set; }

    public bool Accepts { get; set; } = true;

    public bool IsPending { get; set; }

    public bool StoppedByUser { get; set; }

    public bool Schedule(long estimatedBytes)
    {
        if (Accepts)
        {
            Scheduled.Add(estimatedBytes);
        }

        return Accepts;
    }

    public void Cancel()
    {
        Cancels++;
    }
}
