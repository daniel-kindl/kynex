using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The heart rate of the workout (AC-017, invariant 4). Only a live value shows a number. Each other state shows
/// "Unavailable" and names why, so an old value never shows as live.
/// </summary>
/// <param name="formatter">The value formatter.</param>
/// <param name="capture">The heart rate capture of the process.</param>
internal sealed class HeartRatePanel(ValueFormatter formatter, HeartRateCapture capture) : ObservableObject
{
    /// <summary>Gets the value: the live heart rate, or the unavailable text.</summary>
    public string ValueText
    {
        get;
        private set => SetProperty(ref field, value);
    } = formatter.Format(TextKey.HEART_RATE_UNAVAILABLE);

    /// <summary>Gets the source of a live value, or why there is no value.</summary>
    public string StatusText
    {
        get;
        private set => SetProperty(ref field, value);
    } = formatter.Format(TextKey.HEART_RATE_IDLE);

    /// <summary>Gets a value indicating whether the value is live.</summary>
    public bool IsLive
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets a value indicating whether the Bluetooth permission is off, so the user can allow it.</summary>
    public bool IsPermissionDenied
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the shown name of a sensor.</summary>
    /// <param name="formatter">The value formatter.</param>
    /// <param name="sensor">The sensor.</param>
    /// <returns>The advertised name, or the unnamed text.</returns>
    public static string NameOf(ValueFormatter formatter, HeartRateSensor sensor)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        ArgumentNullException.ThrowIfNull(sensor);
        return string.IsNullOrWhiteSpace(sensor.Name) ? formatter.Format(TextKey.SENSOR_UNNAMED) : sensor.Name;
    }

    /// <summary>Shows the state of the capture now.</summary>
    public void Refresh()
    {
        Show(capture.State);
    }

    /// <summary>
    /// Starts the capture for a workout with the preferred sensor. A sensor problem or a store failure here never stops
    /// the workout: the panel then shows why the heart rate is unavailable.
    /// </summary>
    /// <param name="sessionId">The open session.</param>
    /// <returns>A task that completes when the capture handled the start.</returns>
    public async Task StartAsync(Guid sessionId)
    {
        try
        {
            await capture.StartAsync(sessionId, CancellationToken.None).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            // The capture shows no sensor. The workout goes on without heart rate.
        }

        Refresh();
    }

    /// <summary>Stops the capture before the workout ends, so the ledger ends inside the workout.</summary>
    /// <returns>A task that completes when the capture handled the stop.</returns>
    public async Task StopAsync()
    {
        await capture.StopAsync(CancellationToken.None).ConfigureAwait(true);
        Refresh();
    }

    /// <summary>Shows a capture state.</summary>
    /// <param name="state">The state.</param>
    public void Show(HeartRateCaptureState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        string name = state.Sensor is { } sensor ? NameOf(formatter, sensor) : formatter.Format(TextKey.SENSOR_UNNAMED);
        IsLive = state is { Status: HeartRateStatus.Live, BeatsPerMinute: not null };
        IsPermissionDenied = state.Status == HeartRateStatus.PermissionDenied;
        ValueText = IsLive
            ? formatter.Format(TextKey.HEART_RATE_BPM, formatter.Count(state.BeatsPerMinute!.Value))
            : formatter.Format(TextKey.HEART_RATE_UNAVAILABLE);
        StatusText = state.Status switch
        {
            HeartRateStatus.Idle => formatter.Format(TextKey.HEART_RATE_IDLE),
            HeartRateStatus.NoSensor => formatter.Format(TextKey.NO_SENSOR),
            HeartRateStatus.PermissionDenied => formatter.Format(TextKey.HEART_RATE_PERMISSION),
            HeartRateStatus.BluetoothOff => formatter.Format(TextKey.HEART_RATE_BLUETOOTH_OFF),
            HeartRateStatus.Connecting => formatter.Format(TextKey.HEART_RATE_CONNECTING, name),
            HeartRateStatus.Connected => formatter.Format(TextKey.HEART_RATE_WAITING, name),
            HeartRateStatus.Live => formatter.Format(TextKey.HEART_RATE_FROM, name),
            HeartRateStatus.NoContact => formatter.Format(TextKey.HEART_RATE_NO_CONTACT, name),
            HeartRateStatus.Stale => formatter.Format(TextKey.HEART_RATE_STALE, name),
            HeartRateStatus.Reconnecting => formatter.Format(TextKey.HEART_RATE_RECONNECTING, name),
            _ => formatter.Format(TextKey.HEART_RATE_UNAVAILABLE),
        };
    }
}
