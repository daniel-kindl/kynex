namespace Kynex.Core.HeartRate;

/// <summary>The heart rate state for the UI.</summary>
/// <param name="Status">The status.</param>
/// <param name="Sensor">The active sensor, or null when the workout has none.</param>
/// <param name="BeatsPerMinute">The live value. It is null in each status except <see cref="HeartRateStatus.Live"/>.</param>
public sealed record HeartRateCaptureState(HeartRateStatus Status, HeartRateSensor? Sensor, int? BeatsPerMinute)
{
    /// <summary>Gets the state when no workout records heart rate.</summary>
    public static HeartRateCaptureState Idle { get; } = new(HeartRateStatus.Idle, Sensor: null, BeatsPerMinute: null);
}
