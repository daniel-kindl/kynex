using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>A scheduler that accepts each transfer and runs nothing. The test runs the transfer.</summary>
internal sealed class QuietTransferScheduler : IUpdateTransferScheduler
{
    public bool Schedule(long estimatedBytes)
    {
        return true;
    }

    public bool IsPending => false;

    public bool StoppedByUser => false;

    public void Cancel()
    {
    }
}
