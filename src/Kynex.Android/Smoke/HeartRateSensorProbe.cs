using System;
using System.Collections.Generic;
using System.Threading;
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
public sealed class HeartRateSensorProbe(Context context)
{
    private const int REQUIRED_MEASUREMENTS = 5;
    private static readonly TimeSpan s_scanTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan s_stepTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan s_measurementTimeout = TimeSpan.FromSeconds(30);

    private static readonly UUID s_heartRateService = UUID.FromString("0000180d-0000-1000-8000-00805f9b34fb")!;
    private static readonly UUID s_heartRateMeasurement = UUID.FromString("00002a37-0000-1000-8000-00805f9b34fb")!;
    private static readonly UUID s_clientConfiguration = UUID.FromString("00002902-0000-1000-8000-00805f9b34fb")!;

    private readonly Context _context = context;

    public async Task RunAsync()
    {
        BluetoothManager? manager = (BluetoothManager?)_context.GetSystemService(Context.BluetoothService);
        BluetoothAdapter? adapter = manager?.Adapter;
        if (adapter is null || !adapter.IsEnabled || adapter.BluetoothLeScanner is null)
        {
            SmokeReport.Fail("ble.scan", "Bluetooth adapter is off or unavailable");
            NotRunAfter("ble.scan");
            return;
        }

        BluetoothDevice? device = await ScanAsync(adapter.BluetoothLeScanner).ConfigureAwait(false);
        if (device is null)
        {
            SmokeReport.Fail("ble.scan", $"no 0x180D advertiser within {s_scanTimeout.TotalSeconds:0} s");
            NotRunAfter("ble.scan");
            return;
        }

        SmokeReport.Pass("ble.scan", "found a 0x180D advertiser");
        GattSession session = new();
        BluetoothGatt? gatt = Connect(device, session);
        try
        {
            await RunGattAsync(gatt, session).ConfigureAwait(false);
        }
        finally
        {
            gatt?.Disconnect();
            gatt?.Close();
        }
    }

    private BluetoothGatt? Connect(BluetoothDevice device, GattSession session)
    {
#if ANDROID37_0_OR_GREATER
        // Android 17 (API 37) obsoletes the context-based overload.
        if (OperatingSystem.IsAndroidVersionAtLeast(37))
        {
            BluetoothGattConnectionSettings settings = new BluetoothGattConnectionSettings.Builder()
                .SetAutoConnectEnabled(false)!
                .SetTransport((int)BluetoothTransports.Le)!
                .Build()!;
            return device.ConnectGatt(settings, _context.MainExecutor!, session);
        }
#endif
        return device.ConnectGatt(_context, false, session, BluetoothTransports.Le);
    }

    private static async Task RunGattAsync(BluetoothGatt? gatt, GattSession session)
    {
        bool connected = gatt is not null
            && await Completes(session.Connected.Task, s_stepTimeout).ConfigureAwait(false)
            && session.Connected.Task.Result;
        if (!connected)
        {
            SmokeReport.Fail("ble.connect", "GATT connection did not complete");
            NotRunAfter("ble.connect");
            return;
        }

        if (!gatt!.DiscoverServices() || !await Completes(session.ServicesDiscovered.Task, s_stepTimeout).ConfigureAwait(false))
        {
            SmokeReport.Fail("ble.connect", "service discovery did not complete");
            NotRunAfter("ble.connect");
            return;
        }

        SmokeReport.Pass("ble.connect", "connected and discovered services");
        BluetoothGattCharacteristic? characteristic = gatt.GetService(s_heartRateService)?.GetCharacteristic(s_heartRateMeasurement);
        BluetoothGattDescriptor? descriptor = characteristic?.GetDescriptor(s_clientConfiguration);
        if (characteristic is null || descriptor is null)
        {
            SmokeReport.Fail("ble.subscribe", "0x2A37 or its configuration descriptor is missing");
            SmokeReport.NotRun("ble.measurement", "not subscribed");
            return;
        }

        gatt.SetCharacteristicNotification(characteristic, true);
        int status = gatt.WriteDescriptor(descriptor, [.. BluetoothGattDescriptor.EnableNotificationValue!]);
        if (status != (int)CurrentBluetoothStatusCodes.Success || !await Completes(session.DescriptorWritten.Task, s_stepTimeout).ConfigureAwait(false))
        {
            SmokeReport.Fail("ble.subscribe", $"descriptor write status={status}");
            SmokeReport.NotRun("ble.measurement", "not subscribed");
            return;
        }

        SmokeReport.Pass("ble.subscribe", "notifications enabled on 0x2A37");
        if (await Completes(session.EnoughMeasurements.Task, s_measurementTimeout).ConfigureAwait(false))
        {
            SmokeReport.Pass("ble.measurement", session.Summary());
        }
        else
        {
            SmokeReport.Fail("ble.measurement", $"timeout; {session.Summary()}");
        }
    }

    private static async Task<BluetoothDevice?> ScanAsync(BluetoothLeScanner scanner)
    {
        ScanFinder finder = new();
        ScanFilter filter = new ScanFilter.Builder().SetServiceUuid(new ParcelUuid(s_heartRateService))!.Build()!;
        ScanSettings settings = new ScanSettings.Builder().SetScanMode(global::Android.Bluetooth.LE.ScanMode.LowLatency)!.Build()!;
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

    private static void NotRunAfter(string failedCheck)
    {
        string[] order = ["ble.scan", "ble.connect", "ble.subscribe", "ble.measurement"];
        foreach (string check in order[(Array.IndexOf(order, failedCheck) + 1)..])
        {
            SmokeReport.NotRun(check, $"{failedCheck} failed");
        }
    }

    private sealed class ScanFinder : ScanCallback
    {
        public TaskCompletionSource<BluetoothDevice?> Found { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void OnScanResult(ScanCallbackType callbackType, ScanResult? result)
        {
            if (result?.Device is not null)
            {
                Found.TrySetResult(result.Device);
            }
        }

        public override void OnScanFailed(ScanFailure errorCode) => Found.TrySetResult(null);
    }

    private sealed class GattSession : BluetoothGattCallback
    {
        private readonly List<SensorContact> _contacts = [];
        private int _valid;
        private int _invalid;

        public TaskCompletionSource<bool> Connected { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ServicesDiscovered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource DescriptorWritten { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource EnoughMeasurements { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void OnConnectionStateChange(BluetoothGatt? gatt, GattStatus status, ProfileState newState) =>
            Connected.TrySetResult(status == GattStatus.Success && newState == ProfileState.Connected);

        public override void OnServicesDiscovered(BluetoothGatt? gatt, GattStatus status)
        {
            if (status == GattStatus.Success)
            {
                ServicesDiscovered.TrySetResult();
            }
        }

        public override void OnDescriptorWrite(BluetoothGatt? gatt, BluetoothGattDescriptor? descriptor, GattStatus status)
        {
            if (status == GattStatus.Success)
            {
                DescriptorWritten.TrySetResult();
            }
        }

        public override void OnCharacteristicChanged(BluetoothGatt gatt, BluetoothGattCharacteristic characteristic, byte[] value)
        {
            lock (_contacts)
            {
                if (HeartRateMeasurement.TryParse(value, out HeartRateMeasurement? measurement))
                {
                    _valid++;
                    _contacts.Add(measurement.SensorContact);
                }
                else
                {
                    _invalid++;
                }

                if (_valid >= REQUIRED_MEASUREMENTS)
                {
                    EnoughMeasurements.TrySetResult();
                }
            }
        }

        // Reports counts and contact status only, never heart rate values (C-004).
        public string Summary()
        {
            lock (_contacts)
            {
                return $"valid={_valid} invalid={_invalid} contact={string.Join(',', new HashSet<SensorContact>(_contacts))}";
            }
        }
    }
}
