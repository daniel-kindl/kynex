using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Android.Content;
using Android.Health.Connect;
using Android.Health.Connect.DataTypes;
using Android.OS;
using Android.Runtime;
using Java.Time;
using Java.Util.Concurrent;
using Class = Java.Lang.Class;
using Record = Android.Health.Connect.DataTypes.Record;

namespace Kynex.Android.Smoke;

/// <summary>
/// Writes one synthetic heart rate record that this app owns, reads it back by its
/// client record ID, then deletes it. It never reads records of other apps.
/// </summary>
/// <param name="context">The context that owns the Health Connect calls.</param>
internal sealed class HealthConnectProbe(Context context)
{
    private const long SYNTHETIC_BPM = 61;
    private static readonly TimeSpan s_callTimeout = TimeSpan.FromSeconds(20);

    private readonly Context _context = context;

    public async Task RunAsync(bool permissionGranted)
    {
        using Class managerType = Class.FromType(typeof(HealthConnectManager));
        HealthConnectManager? manager = (HealthConnectManager?)_context.GetSystemService(managerType);
        if (manager is null)
        {
            SmokeReport.Fail("healthconnect.available", "HealthConnectManager is not available");
            NotRunRest("Health Connect is not available");
            return;
        }

        SmokeReport.Pass("healthconnect.available", "framework HealthConnectManager");
        if (!permissionGranted)
        {
            NotRunRest("heart rate permissions not granted");
            return;
        }

        string clientRecordId = $"kynex-smoke-{Guid.NewGuid():N}";
        IExecutor executor = _context.MainExecutor!;
        using Class recordType = Class.FromType(typeof(HeartRateRecord));
        if (await InsertAsync(manager, executor, clientRecordId).ConfigureAwait(false))
        {
            await ReadAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
            await DeleteAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
        }
    }

    private static async Task<bool> InsertAsync(HealthConnectManager manager, IExecutor executor, string clientRecordId)
    {
        try
        {
            using HeartRateRecord record = BuildRecord(clientRecordId);
            using InsertRecordsResponse? inserted = await CallAsync<InsertRecordsResponse>(
                receiver => manager.InsertRecords([record], executor, receiver)).ConfigureAwait(false);
            SmokeReport.Pass("healthconnect.insert", "one synthetic record");
            return true;
        }
        catch (Exception exception) when (IsCallFailure(exception))
        {
            SmokeReport.Fail("healthconnect.insert", Describe(exception));
            SmokeReport.NotRun("healthconnect.read", "insert failed");
            SmokeReport.NotRun("healthconnect.delete", "insert failed");
            return false;
        }
    }

    private async Task ReadAsync(HealthConnectManager manager, IExecutor executor, Class recordType, string clientRecordId)
    {
        try
        {
            IList<Record> found = await ReadOwnAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
            bool matches = found.Count == 1
                && found[0] is HeartRateRecord heartRate
                && heartRate.Samples.Count == 1
                && heartRate.Samples[0].BeatsPerMinute == SYNTHETIC_BPM
                && string.Equals(heartRate.Metadata.DataOrigin.PackageName, _context.PackageName, StringComparison.Ordinal);
            if (matches)
            {
                SmokeReport.Pass("healthconnect.read", "read back by client record ID; origin is this app");
            }
            else
            {
                SmokeReport.Fail("healthconnect.read", string.Create(CultureInfo.InvariantCulture, $"records={found.Count}; synthetic record did not match"));
            }
        }
        catch (Exception exception) when (IsCallFailure(exception))
        {
            SmokeReport.Fail("healthconnect.read", Describe(exception));
        }
    }

    private static async Task DeleteAsync(HealthConnectManager manager, IExecutor executor, Class recordType, string clientRecordId)
    {
        try
        {
            using RecordIdFilter filter = RecordIdFilter.FromClientRecordId(recordType, clientRecordId);
            _ = await CallAsync<Java.Lang.Object>(receiver => manager.DeleteRecords([filter], executor, receiver)).ConfigureAwait(false);
            IList<Record> remaining = await ReadOwnAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
            if (remaining.Count == 0)
            {
                SmokeReport.Pass("healthconnect.delete", "synthetic record removed");
            }
            else
            {
                SmokeReport.Fail("healthconnect.delete", string.Create(CultureInfo.InvariantCulture, $"records remaining={remaining.Count}"));
            }
        }
        catch (Exception exception) when (IsCallFailure(exception))
        {
            SmokeReport.Fail("healthconnect.delete", Describe(exception));
        }
    }

    private static HeartRateRecord BuildRecord(string clientRecordId)
    {
        using Instant now = Instant.Now()!;
        using Duration tenMinutes = Duration.OfMinutes(10)!;
        using Duration oneSecond = Duration.OfSeconds(1)!;
        using Instant end = now.Minus(tenMinutes)!;
        using Instant start = end.Minus(oneSecond)!;
        using Metadata.Builder metadataBuilder = new();
        using Metadata metadata = metadataBuilder
            .SetClientRecordId(clientRecordId)!
            .SetRecordingMethod(HealthRecordingMethod.ManualEntry)!
            .Build()!;
        using HeartRateRecord.HeartRateSample sample = new(SYNTHETIC_BPM, start);
        using HeartRateRecord.Builder recordBuilder = new(metadata, start, end, [sample]);
        return recordBuilder.Build()!;
    }

    private static async Task<IList<Record>> ReadOwnAsync(HealthConnectManager manager, IExecutor executor, Class recordType, string clientRecordId)
    {
        using ReadRecordsRequestUsingIds.Builder builder = new(recordType);
        using ReadRecordsRequestUsingIds request = builder.AddClientRecordId(clientRecordId).Build();
        using ReadRecordsResponse? response = await CallAsync<ReadRecordsResponse>(
            receiver => manager.ReadRecords(request, executor, receiver)).ConfigureAwait(false);
        return response is null
            ? throw new InvalidOperationException("Health Connect returned no read response")
            : [.. response.Records.Cast<Record>()];
    }

    private static async Task<T?> CallAsync<T>(Action<IOutcomeReceiver> call)
        where T : Java.Lang.Object
    {
        using OutcomeReceiver<T> receiver = new();
        call(receiver);
        return await receiver.Result.Task.WaitAsync(s_callTimeout).ConfigureAwait(false);
    }

    private static bool IsCallFailure(Exception exception)
    {
        return exception is InvalidOperationException or System.TimeoutException or InvalidCastException or Java.Lang.Exception;
    }

    private static string Describe(Exception exception)
    {
        return exception is InvalidOperationException ? exception.Message : exception.GetType().Name;
    }

    private static void NotRunRest(string reason)
    {
        SmokeReport.NotRun("healthconnect.insert", reason);
        SmokeReport.NotRun("healthconnect.read", reason);
        SmokeReport.NotRun("healthconnect.delete", reason);
    }

    private sealed class OutcomeReceiver<T> : Java.Lang.Object, IOutcomeReceiver
        where T : Java.Lang.Object
    {
        public TaskCompletionSource<T?> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnResult(Java.Lang.Object? result)
        {
            _ = result is null or T
                ? Result.TrySetResult(result as T)
                : Result.TrySetException(new InvalidCastException(result.GetType().Name));
        }

        public void OnError(Java.Lang.Object error)
        {
            HealthConnectException? health = error.JavaCast<HealthConnectException>();
            string message = health is null
                ? $"Health Connect error {error.Class.SimpleName}"
                : $"HealthConnectException code={health.ErrorCode}";
            _ = Result.TrySetException(new InvalidOperationException(message));
        }
    }
}
