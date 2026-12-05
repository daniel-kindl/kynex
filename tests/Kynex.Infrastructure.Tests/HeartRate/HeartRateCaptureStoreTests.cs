using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.HeartRate;

/// <summary>AC-016: a controlled signal and loss scenario gives ordered samples, an explicit gap and the correct source.</summary>
public sealed class HeartRateCaptureStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");
    private static readonly HeartRateSensor s_watch = new("11:22:33:44:55:66", "Watch");

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task ASignalAndLossScenarioIsStoredInOrderWithTheGapAndTheSourceAndSurvivesAReopen()
    {
        SqliteWorkoutStore store = SqliteWorkoutStore.Open(_database.Path, _logger);
        Guid sessionId = (await new WorkoutSessionCommands(store, _clock).StartAsync(Cancel)).Session!.Id;
        HeartRateStore heartRates = new(store);
        await heartRates.SavePreferredAsync(s_strap, Cancel);
        ScriptedHeartRateSource source = new();
        HeartRateCapture capture = new(source, heartRates, _clock, new SilentCaptureListener());
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable disposeCapture = capture.ConfigureAwait(false);

        await capture.StartAsync(sessionId, Cancel);
        await capture.WhenIdleAsync(Cancel);
        for (byte second = 1; second <= 3; second++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            source.Current.OnMeasurement([0x06, (byte)(100 + second)]);
        }

        _clock.Advance(TimeSpan.FromSeconds(1));
        source.Current.OnDisconnected();
        await capture.WhenIdleAsync(Cancel);
        _clock.Advance(TimeSpan.FromSeconds(6));
        source.Current.OnMeasurement([0x06, 110]);
        await capture.SelectAsync(s_watch, Cancel);
        _clock.Advance(TimeSpan.FromSeconds(1));
        source.Current.OnMeasurement([0x00, 90]);
        await capture.StopAsync(Cancel);

        HeartRateEntry[] ledger = [.. await new HeartRateStore(SqliteWorkoutStore.Open(_database.Path, _logger)).ReadAsync(sessionId, Cancel)];
        Assert.Equal(
            [
                HeartRateEntryKind.Connected,
                HeartRateEntryKind.Sample,
                HeartRateEntryKind.Sample,
                HeartRateEntryKind.Sample,
                HeartRateEntryKind.Disconnected,
                HeartRateEntryKind.Reconnecting,
                HeartRateEntryKind.Connected,
                HeartRateEntryKind.Sample,
                HeartRateEntryKind.SourceChanged,
                HeartRateEntryKind.Connected,
                HeartRateEntryKind.Sample,
                HeartRateEntryKind.Stopped,
            ],
            ledger.Select(static entry => entry.Kind));
        Assert.Equal([101, 102, 103, 110, 90], ledger.Where(static entry => entry.Kind == HeartRateEntryKind.Sample).Select(static entry => entry.BeatsPerMinute!.Value));
        Assert.Equal([s_strap, s_strap, s_strap, s_strap, s_watch], ledger.Where(static entry => entry.Kind == HeartRateEntryKind.Sample).Select(static entry => entry.Sensor));
        Assert.Equal(T0.AddSeconds(4), ledger[4].Receipt.Utc);
        Assert.Equal(T0.AddSeconds(10), ledger[7].Receipt.Utc);
        Assert.True(ledger.Zip(ledger.Skip(1)).All(static pair => pair.First.Receipt.Elapsed <= pair.Second.Receipt.Elapsed));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
}
