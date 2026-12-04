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
    private const string PREFERENCES = "kynex_smoke";
    private const string PENDING_RECORD_KEY = "pending_client_record_id";
    private static readonly TimeSpan s_callTimeout = TimeSpan.FromSeconds(20);

    private readonly Context _context = context;

    public async Task RunAsync(bool permissionGranted)
    {
        using Class managerType = Class.FromType(typeof(HealthConnectManager));
        HealthConnectManager? manager = (HealthConnectManager?)_context.GetSystemService(managerType);
        if (manager is null)
        {
            SmokeReport.Fail(SmokeChecks.HEALTH_CONNECT_AVAILABLE, "HealthConnectManager is not available");
            NotRunRest("Health Connect is not available");
            return;
        }

        SmokeReport.Pass(SmokeChecks.HEALTH_CONNECT_AVAILABLE, "framework HealthConnectManager");
        if (!permissionGranted)
        {
            NotRunRest("heart rate permissions not granted");
            return;
        }

        IExecutor executor = _context.MainExecutor!;
        using Class recordType = Class.FromType(typeof(HeartRateRecord));
        using ISharedPreferences preferences = _context.GetSharedPreferences(PREFERENCES, FileCreationMode.Private)!;

        // A crash in an earlier run can leave its synthetic record. Remove it first.
        string? stale = preferences.GetString(PENDING_RECORD_KEY, defValue: null);
        if (stale is not null && await TryDeleteAsync(manager, executor, recordType, stale).ConfigureAwait(false))
        {
            SetPending(preferences, clientRecordId: null);
        }

        string clientRecordId = $"kynex-smoke-{Guid.NewGuid():N}";
        SetPending(preferences, clientRecordId);
        if (!await InsertAsync(manager, executor, clientRecordId).ConfigureAwait(false))
        {
            // The insert can fail after Health Connect stored the record, for example on a timeout.
            if (await TryDeleteAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false))
            {
                SetPending(preferences, clientRecordId: null);
            }

            return;
        }

        await ReadAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
        if (await DeleteAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false))
        {
            SetPending(preferences, clientRecordId: null);
        }
    }

    private static void SetPending(ISharedPreferences preferences, string? clientRecordId)
    {
        using ISharedPreferencesEditor editor = preferences.Edit()!;
        _ = clientRecordId is null ? editor.Remove(PENDING_RECORD_KEY) : editor.PutString(PENDING_RECORD_KEY, clientRecordId);
        _ = editor.Commit();
    }

    private static async Task<bool> TryDeleteAsync(HealthConnectManager manager, IExecutor executor, Class recordType, string clientRecordId)
    {
        try
        {
            using RecordIdFilter filter = RecordIdFilter.FromClientRecordId(recordType, clientRecordId);
            _ = await CallAsync<Java.Lang.Object>(receiver => manager.DeleteRecords([filter], executor, receiver)).ConfigureAwait(false);
            IList<Record> remaining = await ReadOwnAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
            return remaining.Count == 0;
        }
        catch (Exception exception) when (IsCallFailure(exception))
        {
            return false;
        }
    }

    private static async Task<bool> InsertAsync(HealthConnectManager manager, IExecutor executor, string clientRecordId)
    {
        try
        {
            using HeartRateRecord record = BuildRecord(clientRecordId);
            using InsertRecordsResponse? inserted = await CallAsync<InsertRecordsResponse>(
                receiver => manager.InsertRecords([record], executor, receiver)).ConfigureAwait(false);
            SmokeReport.Pass(SmokeChecks.HEALTH_CONNECT_INSERT, "one synthetic record");
            return true;
        }
        catch (Exception exception) when (IsCallFailure(exception))
        {
            SmokeReport.Fail(SmokeChecks.HEALTH_CONNECT_INSERT, Describe(exception));
            SmokeReport.NotRun(SmokeChecks.HEALTH_CONNECT_READ, "insert failed");
            SmokeReport.NotRun(SmokeChecks.HEALTH_CONNECT_DELETE, "insert failed");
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
                SmokeReport.Pass(SmokeChecks.HEALTH_CONNECT_READ, "read back by client record ID; origin is this app");
            }
            else
            {
                SmokeReport.Fail(SmokeChecks.HEALTH_CONNECT_READ, string.Create(CultureInfo.InvariantCulture, $"records={found.Count}; synthetic record did not match"));
            }
        }
        catch (Exception exception) when (IsCallFailure(exception))
        {
            SmokeReport.Fail(SmokeChecks.HEALTH_CONNECT_READ, Describe(exception));
        }
    }

    private static async Task<bool> DeleteAsync(HealthConnectManager manager, IExecutor executor, Class recordType, string clientRecordId)
    {
        try
        {
            using RecordIdFilter filter = RecordIdFilter.FromClientRecordId(recordType, clientRecordId);
            _ = await CallAsync<Java.Lang.Object>(receiver => manager.DeleteRecords([filter], executor, receiver)).ConfigureAwait(false);
            IList<Record> remaining = await ReadOwnAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
            if (remaining.Count == 0)
            {
                SmokeReport.Pass(SmokeChecks.HEALTH_CONNECT_DELETE, "synthetic record removed");
                return true;
            }

            SmokeReport.Fail(SmokeChecks.HEALTH_CONNECT_DELETE, string.Create(CultureInfo.InvariantCulture, $"records remaining={remaining.Count}"));
            return false;
        }
        catch (Exception exception) when (IsCallFailure(exception))
        {
            SmokeReport.Fail(SmokeChecks.HEALTH_CONNECT_DELETE, Describe(exception));
            return false;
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
        SmokeReport.NotRun(SmokeChecks.HEALTH_CONNECT_INSERT, reason);
        SmokeReport.NotRun(SmokeChecks.HEALTH_CONNECT_READ, reason);
        SmokeReport.NotRun(SmokeChecks.HEALTH_CONNECT_DELETE, reason);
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
