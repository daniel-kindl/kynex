using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>Gives the facts of the pending APK that a test sets.</summary>
internal sealed class FakeApkInspector : IApkInspector
{
    public ApkFacts? Facts { get; set; }

    public int Calls { get; private set; }

    public Task<ApkFacts?> InspectPendingAsync(CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(Facts);
    }
}
