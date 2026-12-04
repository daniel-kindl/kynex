using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Android.Content;
using Android.Health.Connect;
using Android.Health.Connect.DataTypes;
using Android.OS;
using Android.Runtime;
using Class = Java.Lang.Class;
using Record = Android.Health.Connect.DataTypes.Record;
using Java.Time;
using Java.Util.Concurrent;

namespace Kynex.Android.Smoke;

/// <summary>
/// Writes one synthetic heart rate record that this app owns, reads it back by its
/// client record ID, then deletes it. It never reads records of other apps.
/// </summary>
public sealed class HealthConnectProbe(Context context)
{
    private const long SYNTHETIC_BPM = 61;
    private static readonly TimeSpan s_callTimeout = TimeSpan.FromSeconds(20);

    private readonly Context _context = context;

    public async Task RunAsync(bool permissionGranted)
    {
        HealthConnectManager? manager = (HealthConnectManager?)_context.GetSystemService(Class.FromType(typeof(HealthConnectManager)));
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
        Class recordType = Class.FromType(typeof(HeartRateRecord));

        try
        {
            await CallAsync<InsertRecordsResponse>(receiver => manager.InsertRecords([BuildRecord(clientRecordId)], executor, receiver)).ConfigureAwait(false);
            SmokeReport.Pass("healthconnect.insert", "one synthetic record");
        }
        catch (System.Exception exception)
        {
            SmokeReport.Fail("healthconnect.insert", Describe(exception));
            SmokeReport.NotRun("healthconnect.read", "insert failed");
            SmokeReport.NotRun("healthconnect.delete", "insert failed");
            return;
        }

        try
        {
            IList<Record> found = await ReadOwnAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
            bool matches = found.Count == 1
                && found[0] is HeartRateRecord heartRate
                && heartRate.Samples.Count == 1
                && heartRate.Samples[0].BeatsPerMinute == SYNTHETIC_BPM
                && heartRate.Metadata.DataOrigin.PackageName == _context.PackageName;
            if (matches)
            {
                SmokeReport.Pass("healthconnect.read", "read back by client record ID; origin is this app");
            }
            else
            {
                SmokeReport.Fail("healthconnect.read", $"records={found.Count}; synthetic record did not match");
            }
        }
        catch (System.Exception exception)
        {
            SmokeReport.Fail("healthconnect.read", Describe(exception));
        }

        try
        {
            await CallAsync<Java.Lang.Void>(receiver => manager.DeleteRecords([RecordIdFilter.FromClientRecordId(recordType, clientRecordId)], executor, receiver)).ConfigureAwait(false);
            IList<Record> remaining = await ReadOwnAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
            if (remaining.Count == 0)
            {
                SmokeReport.Pass("healthconnect.delete", "synthetic record removed");
            }
            else
            {
                SmokeReport.Fail("healthconnect.delete", $"records remaining={remaining.Count}");
            }
        }
        catch (System.Exception exception)
        {
            SmokeReport.Fail("healthconnect.delete", Describe(exception));
        }
    }

    private static HeartRateRecord BuildRecord(string clientRecordId)
    {
        Instant end = Instant.Now()!.Minus(Duration.OfMinutes(10))!;
        Instant start = end.Minus(Duration.OfSeconds(1))!;
        Metadata metadata = new Metadata.Builder()
            .SetClientRecordId(clientRecordId)!
            .SetRecordingMethod(HealthRecordingMethod.ManualEntry)!
            .Build()!;
        List<HeartRateRecord.HeartRateSample> samples = [new HeartRateRecord.HeartRateSample(SYNTHETIC_BPM, start)];
        return new HeartRateRecord.Builder(metadata, start, end, samples).Build()!;
    }

    private static async Task<IList<Record>> ReadOwnAsync(HealthConnectManager manager, IExecutor executor, Class recordType, string clientRecordId)
    {
        ReadRecordsRequestUsingIds request = new ReadRecordsRequestUsingIds.Builder(recordType)
            .AddClientRecordId(clientRecordId)!
            .Build()!;
        ReadRecordsResponse response = await CallAsync<ReadRecordsResponse>(receiver => manager.ReadRecords(request, executor, receiver)).ConfigureAwait(false);
        return [.. response.Records.Cast<Record>()];
    }

    private static async Task<T> CallAsync<T>(Action<IOutcomeReceiver> call)
        where T : Java.Lang.Object
    {
        OutcomeReceiver<T> receiver = new();
        call(receiver);
        return await receiver.Result.Task.WaitAsync(s_callTimeout).ConfigureAwait(false);
    }

    private static string Describe(System.Exception exception) =>
        exception is HealthConnectCallException call ? $"HealthConnectException code={call.ErrorCode}" : exception.GetType().Name;

    private static void NotRunRest(string reason)
    {
        SmokeReport.NotRun("healthconnect.insert", reason);
        SmokeReport.NotRun("healthconnect.read", reason);
        SmokeReport.NotRun("healthconnect.delete", reason);
    }

    private sealed class HealthConnectCallException(HealthConnectExceptionErrorReason errorCode) : System.Exception($"Health Connect error {errorCode}")
    {
        public HealthConnectExceptionErrorReason ErrorCode { get; } = errorCode;
    }

    private sealed class OutcomeReceiver<T> : Java.Lang.Object, IOutcomeReceiver
        where T : Java.Lang.Object
    {
        public TaskCompletionSource<T> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnResult(Java.Lang.Object? result)
        {
            if (result is T typed)
            {
                Result.TrySetResult(typed);
            }
            else if (result is null && typeof(T) == typeof(Java.Lang.Void))
            {
                Result.TrySetResult(null!);
            }
            else
            {
                Result.TrySetException(new InvalidCastException(result?.GetType().Name ?? "null"));
            }
        }

        public void OnError(Java.Lang.Object error)
        {
            HealthConnectException? health = null;
            try
            {
                health = error.JavaCast<HealthConnectException>();
            }
            catch (InvalidCastException)
            {
            }

            Result.TrySetException(health is null
                ? new InvalidOperationException(error.Class.SimpleName)
                : new HealthConnectCallException(health.ErrorCode));
        }
    }
}
