using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Android;
using Android.Bluetooth;
using Android.Bluetooth.LE;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Java.Util;
using Kynex.Core.HeartRate;

namespace Kynex.Android.Platform;

/// <summary>
/// The standard BLE Heart Rate Service of the phone (D-023, C-007): it finds the peripherals that advertise 0x180D,
/// connects with GATT and subscribes to the Heart Rate Measurement notifications (0x2A37). It sends each payload to the
/// capture as it is. It holds no sensor data of its own.
/// </summary>
/// <param name="context">The application context.</param>
internal sealed class BleHeartRateSource(Context context) : IHeartRateSource
{
    private static readonly TimeSpan s_connectTimeout = TimeSpan.FromSeconds(20);
    private static readonly UUID s_heartRateService = UUID.FromString("0000180d-0000-1000-8000-00805f9b34fb")!;
    private static readonly UUID s_heartRateMeasurement = UUID.FromString("00002a37-0000-1000-8000-00805f9b34fb")!;
    private static readonly UUID s_clientConfiguration = UUID.FromString("00002902-0000-1000-8000-00805f9b34fb")!;

    private readonly Context _context = context;

    /// <inheritdoc/>
    public HeartRateAvailability Availability
    {
        get
        {
            bool granted = _context.CheckSelfPermission(Manifest.Permission.BluetoothScan) == Permission.Granted
                && _context.CheckSelfPermission(Manifest.Permission.BluetoothConnect) == Permission.Granted;
            return (granted, Adapter?.IsEnabled == true) switch
            {
                (false, _) => HeartRateAvailability.PermissionDenied,
                (true, false) => HeartRateAvailability.BluetoothOff,
                (true, true) => HeartRateAvailability.Available,
            };
        }
    }

    private BluetoothAdapter? Adapter => ((BluetoothManager?)_context.GetSystemService(Context.BluetoothService))?.Adapter;

    /// <inheritdoc/>
    public async IAsyncEnumerable<HeartRateSensor> FindAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        BluetoothLeScanner? scanner = Availability == HeartRateAvailability.Available ? Adapter?.BluetoothLeScanner : null;
        if (scanner is null)
        {
            yield break;
        }

        using ScanFinder finder = new();
        using ParcelUuid serviceUuid = new(s_heartRateService);
        using ScanFilter.Builder filterBuilder = new();
        using ScanFilter filter = filterBuilder.SetServiceUuid(serviceUuid)!.Build()!;
        using ScanSettings.Builder settingsBuilder = new();
        using ScanSettings settings = settingsBuilder.SetScanMode(global::Android.Bluetooth.LE.ScanMode.LowLatency)!.Build()!;
        scanner.StartScan([filter], settings, finder);
        try
        {
            await foreach (HeartRateSensor sensor in finder.Found.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                yield return sensor;
            }
        }
        finally
        {
            StopScan(scanner, finder);
        }
    }

    /// <inheritdoc/>
    public async Task<IAsyncDisposable?> ConnectAsync(HeartRateSensor sensor, IHeartRateObserver observer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sensor);
        ArgumentNullException.ThrowIfNull(observer);
        BluetoothAdapter? adapter = Adapter;
        if (Availability != HeartRateAvailability.Available || adapter is null || !BluetoothAdapter.CheckBluetoothAddress(sensor.Address))
        {
            return null;
        }

        GattSession session = new(observer);
        BluetoothGatt? gatt;
        using (BluetoothDevice? device = adapter.GetRemoteDevice(sensor.Address))
        {
            gatt = device is null ? null : Connect(device, session);
        }

        if (gatt is null)
        {
            session.Dispose();
            return null;
        }

        session.Gatt = gatt;
        try
        {
            if (await session.Subscribed.Task.WaitAsync(s_connectTimeout, cancellationToken).ConfigureAwait(false))
            {
                return session;
            }
        }
        catch (Exception exception) when (exception is TimeoutException or System.OperationCanceledException)
        {
            // The attempt failed. The capture tries again.
        }

        await session.DisposeAsync().ConfigureAwait(false);
        return null;
    }

    private static void StopScan(BluetoothLeScanner scanner, ScanCallback finder)
    {
        try
        {
            scanner.StopScan(finder);
        }
        catch (Java.Lang.IllegalStateException)
        {
            // Bluetooth turned off during the scan, so the scan has already stopped.
        }
    }

    private BluetoothGatt? Connect(BluetoothDevice device, GattSession session)
    {
        // Android 17 (API 37) obsoletes the context-based overload. Android 16 (API 36) needs it.
        if (OperatingSystem.IsAndroidVersionAtLeast(37))
        {
            using BluetoothGattConnectionSettings.Builder builder = new();
            using BluetoothGattConnectionSettings settings = builder
                .SetAutoConnectEnabled(autoConnectEnabled: false)!
                .SetTransport((int)BluetoothTransports.Le)!
                .Build()!;
            return device.ConnectGatt(settings, _context.MainExecutor!, session);
        }

        return device.ConnectGatt(_context, autoConnect: false, session, BluetoothTransports.Le);
    }

    /// <summary>Sends each sensor found once. The scan reports a sensor many times.</summary>
    private sealed class ScanFinder : ScanCallback
    {
        private readonly HashSet<string> _seen = [with(StringComparer.Ordinal)];
        private readonly Lock _gate = new();

        public Channel<HeartRateSensor> Found { get; } = Channel.CreateUnbounded<HeartRateSensor>();

        public override void OnScanResult(ScanCallbackType callbackType, ScanResult? result)
        {
            string? address = result?.Device?.Address;
            if (address is null)
            {
                return;
            }

            lock (_gate)
            {
                if (!_seen.Add(address))
                {
                    return;
                }
            }

            string name = result!.ScanRecord?.DeviceName ?? string.Empty;
            _ = Found.Writer.TryWrite(new HeartRateSensor(address, name.Length <= 248 ? name : name[..248]));
        }

        public override void OnScanFailed(ScanFailure errorCode)
        {
            _ = Found.Writer.TryComplete();
        }
    }

    /// <summary>
    /// One GATT connection: it discovers the services, enables the 0x2A37 notifications and then sends each payload and
    /// the disconnect to the observer. Dispose disconnects and closes it.
    /// </summary>
    /// <param name="observer">The observer of the capture.</param>
    private sealed class GattSession(IHeartRateObserver observer) : BluetoothGattCallback, IAsyncDisposable
    {
        private int _closed;

        public BluetoothGatt? Gatt { get; set; }

        public TaskCompletionSource<bool> Subscribed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void OnConnectionStateChange(BluetoothGatt? gatt, GattStatus status, ProfileState newState)
        {
            if (newState == ProfileState.Connected && status == GattStatus.Success)
            {
                if (gatt?.DiscoverServices() != true)
                {
                    _ = Subscribed.TrySetResult(false);
                }

                return;
            }

            if (newState == ProfileState.Disconnected && !Subscribed.TrySetResult(false) && Volatile.Read(ref _closed) == 0)
            {
                observer.OnDisconnected();
            }
        }

        public override void OnServicesDiscovered(BluetoothGatt? gatt, GattStatus status)
        {
            BluetoothGattCharacteristic? characteristic = status == GattStatus.Success
                ? gatt?.GetService(s_heartRateService)?.GetCharacteristic(s_heartRateMeasurement)
                : null;
            BluetoothGattDescriptor? descriptor = characteristic?.GetDescriptor(s_clientConfiguration);
            if (gatt is null || characteristic is null || descriptor is null || !gatt.SetCharacteristicNotification(characteristic, enable: true))
            {
                _ = Subscribed.TrySetResult(false);
                return;
            }

            int written = gatt.WriteDescriptor(descriptor, [.. BluetoothGattDescriptor.EnableNotificationValue!]);
            if (written != (int)CurrentBluetoothStatusCodes.Success)
            {
                _ = Subscribed.TrySetResult(false);
            }
        }

        public override void OnDescriptorWrite(BluetoothGatt? gatt, BluetoothGattDescriptor? descriptor, GattStatus status)
        {
            _ = Subscribed.TrySetResult(status == GattStatus.Success);
        }

        public override void OnCharacteristicChanged(BluetoothGatt gatt, BluetoothGattCharacteristic characteristic, byte[] value)
        {
            if (Volatile.Read(ref _closed) == 0 && characteristic?.Uuid?.Equals(s_heartRateMeasurement) == true)
            {
                observer.OnMeasurement(value);
            }
        }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _closed, 1) == 0)
            {
                BluetoothGatt? gatt = Gatt;
                Gatt = null;
                gatt?.Disconnect();
                gatt?.Close();
                gatt?.Dispose();
                Dispose();
            }

            return ValueTask.CompletedTask;
        }
    }
}
