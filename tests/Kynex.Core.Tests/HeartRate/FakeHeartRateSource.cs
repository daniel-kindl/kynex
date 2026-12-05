using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;

namespace Kynex.Core.Tests.HeartRate;

/// <summary>A heart rate source that the test controls. Each connect attempt waits until the test completes it.</summary>
/// <param name="clock">The clock that stamps each connect attempt.</param>
internal sealed class FakeHeartRateSource(TimeProvider clock) : IHeartRateSource
{
    private readonly List<FakeConnectAttempt> _attempts = [];

    public HeartRateAvailability Availability { get; set; } = HeartRateAvailability.Available;

    public IReadOnlyList<FakeConnectAttempt> Attempts => _attempts;

    public FakeConnectAttempt LastAttempt => _attempts[^1];

    public List<HeartRateSensor> Advertisers { get; } = [];

    public async IAsyncEnumerable<HeartRateSensor> FindAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (HeartRateSensor sensor in Advertisers)
        {
            await Task.Yield();
            yield return sensor;
        }
    }

    public Task<IAsyncDisposable?> ConnectAsync(HeartRateSensor sensor, IHeartRateObserver observer, CancellationToken cancellationToken)
    {
        FakeConnectAttempt attempt = new(sensor, observer, clock.GetUtcNow());
        _attempts.Add(attempt);
        return attempt.Result.Task;
    }
}
