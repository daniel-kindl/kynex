using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

internal sealed class FakeWorkoutProbe : IOpenWorkoutProbe
{
    public bool Open { get; set; }

    public Task<bool> IsWorkoutOpenAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(Open);
    }
}
