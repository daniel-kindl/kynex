using System;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;

namespace Kynex.Tests;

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

    /// <summary>Gets or sets a value indicating whether the close throws, as a platform close can.</summary>
    public bool ThrowOnDispose { get; set; }

    public void Succeed()
    {
        _ = Result.TrySetResult(this);
    }

    public void Fail()
    {
        _ = Result.TrySetResult(null);
    }

    public void Throw(Exception exception)
    {
        _ = Result.TrySetException(exception);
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
        return ThrowOnDispose ? throw new InvalidOperationException("The test sensor did not close.") : ValueTask.CompletedTask;
    }
}
