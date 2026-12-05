using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;

namespace Kynex.Infrastructure.Tests.HeartRate;

/// <summary>A heart rate source that connects at once. The test sends notifications and disconnects through it.</summary>
internal sealed class ScriptedHeartRateSource : IHeartRateSource
{
    private readonly List<IHeartRateObserver> _observers = [];

    public HeartRateAvailability Availability => HeartRateAvailability.Available;

    public IHeartRateObserver Current => _observers[^1];

    public int Attempts => _observers.Count;

    public async IAsyncEnumerable<HeartRateSensor> FindAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);
        yield break;
    }

    public Task<IAsyncDisposable?> ConnectAsync(HeartRateSensor sensor, IHeartRateObserver observer, CancellationToken cancellationToken)
    {
        _observers.Add(observer);
        return Task.FromResult<IAsyncDisposable?>(new Connection());
    }

    private sealed class Connection : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}
