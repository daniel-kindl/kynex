using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Android.Bluetooth;
using Android.Bluetooth.LE;
using Android.Content;
using Android.OS;
using Java.Util;
using Kynex.Core.HeartRate;

namespace Kynex.Android.Smoke;

/// <summary>
/// Finds one standard BLE Heart Rate Service peripheral (0x180D), subscribes to the
/// Heart Rate Measurement characteristic (0x2A37) and decodes notifications with Core.
/// </summary>
/// <param name="context">The service context that owns the connection.</param>
internal sealed class HeartRateSensorProbe(Context context)
{
    private const int REQUIRED_MEASUREMENTS = 5;
    private static readonly TimeSpan s_scanTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan s_stepTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan s_measurementTimeout = TimeSpan.FromSeconds(30);

    private static readonly UUID s_heartRateService = UUID.FromString("0000180d-0000-1000-8000-00805f9b34fb")!;
    private static readonly UUID s_heartRateMeasurement = UUID.FromString("00002a37-0000-1000-8000-00805f9b34fb")!;
    private static readonly UUID s_clientConfiguration = UUID.FromString("00002902-0000-1000-8000-00805f9b34fb")!;

    private static readonly string[] s_checkOrder = [SmokeChecks.BLE_SCAN, SmokeChecks.BLE_CONNECT, SmokeChecks.BLE_SUBSCRIBE, SmokeChecks.BLE_MEASUREMENT];

    private readonly Context _context = context;

    public async Task RunAsync()
    {
        BluetoothManager? manager = (BluetoothManager?)_context.GetSystemService(Context.BluetoothService);
        BluetoothAdapter? adapter = manager?.Adapter;
        if (adapter?.IsEnabled != true || adapter.BluetoothLeScanner is null)
        {
            SmokeReport.Fail(SmokeChecks.BLE_SCAN, "Bluetooth adapter is off or unavailable");
            NotRunAfter(SmokeChecks.BLE_SCAN);
            return;
        }

        BluetoothDevice? device = await ScanAsync(adapter.BluetoothLeScanner).ConfigureAwait(false);
        if (device is null)
        {
            SmokeReport.Fail(SmokeChecks.BLE_SCAN, string.Create(CultureInfo.InvariantCulture, $"no 0x180D advertiser within {s_scanTimeout.TotalSeconds:0} s"));
            NotRunAfter(SmokeChecks.BLE_SCAN);
            return;
        }

        SmokeReport.Pass(SmokeChecks.BLE_SCAN, "found a 0x180D advertiser");
        using GattSession session = new();
        BluetoothGatt? gatt = Connect(device, session);
        try
        {
            await RunGattAsync(gatt, session).ConfigureAwait(false);
        }
        finally
        {
            gatt?.Disconnect();
            gatt?.Close();
            gatt?.Dispose();
        }
    }

    private static async Task RunGattAsync(BluetoothGatt? gatt, GattSession session)
    {
        if (gatt is null || !await CompletesWith(session.Connected.Task, s_stepTimeout).ConfigureAwait(false))
        {
            SmokeReport.Fail(SmokeChecks.BLE_CONNECT, "GATT connection did not complete");
            NotRunAfter(SmokeChecks.BLE_CONNECT);
            return;
        }

        if (!gatt.DiscoverServices() || !await Completes(session.ServicesDiscovered.Task, s_stepTimeout).ConfigureAwait(false))
        {
            SmokeReport.Fail(SmokeChecks.BLE_CONNECT, "service discovery did not complete");
            NotRunAfter(SmokeChecks.BLE_CONNECT);
            return;
        }

        SmokeReport.Pass(SmokeChecks.BLE_CONNECT, "connected and discovered services");
        BluetoothGattCharacteristic? characteristic = gatt.GetService(s_heartRateService)?.GetCharacteristic(s_heartRateMeasurement);
        BluetoothGattDescriptor? descriptor = characteristic?.GetDescriptor(s_clientConfiguration);
        if (characteristic is null || descriptor is null)
        {
            SmokeReport.Fail(SmokeChecks.BLE_SUBSCRIBE, "0x2A37 or its configuration descriptor is missing");
            SmokeReport.NotRun(SmokeChecks.BLE_MEASUREMENT, "not subscribed");
            return;
        }

        _ = gatt.SetCharacteristicNotification(characteristic, enable: true);
        int status = gatt.WriteDescriptor(descriptor, [.. BluetoothGattDescriptor.EnableNotificationValue!]);
        if (status != (int)CurrentBluetoothStatusCodes.Success || !await Completes(session.DescriptorWritten.Task, s_stepTimeout).ConfigureAwait(false))
        {
            SmokeReport.Fail(SmokeChecks.BLE_SUBSCRIBE, string.Create(CultureInfo.InvariantCulture, $"descriptor write status={status}"));
            SmokeReport.NotRun(SmokeChecks.BLE_MEASUREMENT, "not subscribed");
            return;
        }

        SmokeReport.Pass(SmokeChecks.BLE_SUBSCRIBE, "notifications enabled on 0x2A37");
        if (await Completes(session.EnoughMeasurements.Task, s_measurementTimeout).ConfigureAwait(false))
        {
            SmokeReport.Pass(SmokeChecks.BLE_MEASUREMENT, session.Summary());
        }
        else
        {
            SmokeReport.Fail(SmokeChecks.BLE_MEASUREMENT, $"timeout; {session.Summary()}");
        }
    }

    private static async Task<BluetoothDevice?> ScanAsync(BluetoothLeScanner scanner)
    {
        using ScanFinder finder = new();
        using ParcelUuid serviceUuid = new(s_heartRateService);
        using ScanFilter.Builder filterBuilder = new();
        using ScanFilter filter = filterBuilder.SetServiceUuid(serviceUuid)!.Build()!;
        using ScanSettings.Builder settingsBuilder = new();
        using ScanSettings settings = settingsBuilder.SetScanMode(global::Android.Bluetooth.LE.ScanMode.LowLatency)!.Build()!;
        scanner.StartScan([filter], settings, finder);
        try
        {
            return await finder.Found.Task.WaitAsync(s_scanTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            scanner.StopScan(finder);
        }
    }

    private static async Task<bool> Completes(Task task, TimeSpan timeout)
    {
        try
        {
            await task.WaitAsync(timeout).ConfigureAwait(false);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    private static async Task<bool> CompletesWith(Task<bool> task, TimeSpan timeout)
    {
        try
        {
            return await task.WaitAsync(timeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    private static void NotRunAfter(string failedCheck)
    {
        foreach (string check in s_checkOrder[(Array.IndexOf(s_checkOrder, failedCheck) + 1)..])
        {
            SmokeReport.NotRun(check, $"{failedCheck} failed");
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

    private sealed class ScanFinder : ScanCallback
    {
        public TaskCompletionSource<BluetoothDevice?> Found { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void OnScanResult(ScanCallbackType callbackType, ScanResult? result)
        {
            if (result?.Device is not null)
            {
                _ = Found.TrySetResult(result.Device);
            }
        }

        public override void OnScanFailed(ScanFailure errorCode)
        {
            _ = Found.TrySetResult(null);
        }
    }

    private sealed class GattSession : BluetoothGattCallback
    {
        private readonly System.Threading.Lock _gate = new();
        private readonly HashSet<SensorContact> _contacts = [];
        private int _valid;
        private int _invalid;

        public TaskCompletionSource<bool> Connected { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ServicesDiscovered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource DescriptorWritten { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource EnoughMeasurements { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void OnConnectionStateChange(BluetoothGatt? gatt, GattStatus status, ProfileState newState)
        {
            _ = Connected.TrySetResult(status == GattStatus.Success && newState == ProfileState.Connected);
        }

        public override void OnServicesDiscovered(BluetoothGatt? gatt, GattStatus status)
        {
            if (status == GattStatus.Success)
            {
                _ = ServicesDiscovered.TrySetResult();
            }
        }

        public override void OnDescriptorWrite(BluetoothGatt? gatt, BluetoothGattDescriptor? descriptor, GattStatus status)
        {
            if (status == GattStatus.Success)
            {
                _ = DescriptorWritten.TrySetResult();
            }
        }

        public override void OnCharacteristicChanged(BluetoothGatt gatt, BluetoothGattCharacteristic characteristic, byte[] value)
        {
            lock (_gate)
            {
                if (HeartRateMeasurement.TryParse(value, out HeartRateMeasurement? measurement))
                {
                    _valid++;
                    _ = _contacts.Add(measurement.SensorContact);
                }
                else
                {
                    _invalid++;
                }

                if (_valid >= REQUIRED_MEASUREMENTS)
                {
                    _ = EnoughMeasurements.TrySetResult();
                }
            }
        }

        /// <summary>Reports counts and contact status only, never heart rate values (C-004).</summary>
        /// <returns>The measurement summary.</returns>
        public string Summary()
        {
            lock (_gate)
            {
                return string.Create(CultureInfo.InvariantCulture, $"valid={_valid} invalid={_invalid} contact={string.Join(',', _contacts)}");
            }
        }
    }
}
