using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>An update state store in memory. It can fail on demand.</summary>
internal sealed class MemoryUpdateStateStore : IUpdateStateStore
{
    public UpdateState State { get; set; } = UpdateState.Empty;

    public bool FailLoad { get; set; }

    public bool FailSave { get; set; }

    public int Saves { get; private set; }

    public Task<UpdateState> LoadAsync(CancellationToken cancellationToken)
    {
        return FailLoad ? Task.FromException<UpdateState>(new UpdateStateException("load failed")) : Task.FromResult(State);
    }

    public Task SaveAsync(UpdateState state, CancellationToken cancellationToken)
    {
        if (FailSave)
        {
            return Task.FromException(new UpdateStateException("save failed"));
        }

        State = state;
        Saves++;
        return Task.CompletedTask;
    }
}
