using System;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;

namespace Kynex.Core.Tests.HeartRate;

/// <summary>One connect attempt. The test completes it, sends notifications and disconnects it.</summary>
/// <param name="sensor">The sensor of the attempt.</param>
/// <param name="observer">The observer that the capture gave.</param>
/// <param name="startedUtc">When the attempt started.</param>
internal sealed class FakeConnectAttempt(HeartRateSensor sensor, IHeartRateObserver observer, DateTimeOffset startedUtc) : IAsyncDisposable
{
    public HeartRateSensor Sensor { get; } = sensor;

    public DateTimeOffset StartedUtc { get; } = startedUtc;

    /// <summary>Gets the result. The continuation of the capture runs at once, so a test sees it after WhenIdleAsync.</summary>
    public TaskCompletionSource<IAsyncDisposable?> Result { get; } = new();

    public bool Disposed { get; private set; }

    public void Succeed()
    {
        _ = Result.TrySetResult(this);
    }

    public void Fail()
    {
        _ = Result.TrySetResult(null);
    }

    public void Notify(params byte[] payload)
    {
        observer.OnMeasurement(payload);
    }

    public void Disconnect()
    {
        observer.OnDisconnected();
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}
