using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>A notifier that posts nothing.</summary>
internal sealed class QuietUpdateNotifier : IUpdateNotifier
{
    public void ShowAvailable(UpdateCandidate candidate)
    {
    }

    public void RequestAccess()
    {
    }
}
