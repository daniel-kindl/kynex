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
    private const string CLIENT_ID_PREFIX = "kynex-smoke-";
    private const int LEFTOVER_PAGE_SIZE = 1000;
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

        // A crash or a failed delete in an earlier run can leave a synthetic record.
        // Health Connect keeps the records of an uninstalled app, so find them in Health Connect.
        int leftovers = await RemoveLeftoversAsync(manager, executor, recordType).ConfigureAwait(false);

        string clientRecordId = CLIENT_ID_PREFIX + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
        if (!await InsertAsync(manager, executor, clientRecordId, leftovers).ConfigureAwait(false))
        {
            // The insert can fail after Health Connect stored the record, for example on a timeout.
            _ = await RemoveLeftoversAsync(manager, executor, recordType).ConfigureAwait(false);
            return;
        }

        await ReadAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
        await DeleteAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes each synthetic record that this app wrote earlier. The read uses this app as the
    /// only data origin, so it never returns records of other apps.
    /// </summary>
    /// <param name="manager">The Health Connect manager.</param>
    /// <param name="executor">The executor for the callbacks.</param>
    /// <param name="recordType">The heart rate record class.</param>
    /// <returns>The number of records deleted, or -1 when the cleanup failed.</returns>
    private async Task<int> RemoveLeftoversAsync(HealthConnectManager manager, IExecutor executor, Class recordType)
    {
        try
        {
            using DataOrigin.Builder originBuilder = new();
            using DataOrigin origin = originBuilder.SetPackageName(_context.PackageName!)!.Build()!;
            using Instant now = Instant.Now()!;
            using Duration window = Duration.OfDays(30)!;
            using Instant from = now.Minus(window)!;
            using TimeInstantRangeFilter.Builder rangeBuilder = new();
            using TimeInstantRangeFilter range = rangeBuilder.SetStartTime(from)!.SetEndTime(now)!.Build()!;
            using ReadRecordsRequestUsingFilters.Builder requestBuilder = new(recordType);
            using ReadRecordsRequestUsingFilters request = requestBuilder
                .AddDataOrigins(origin)!
                .SetTimeRangeFilter(range)!
                .SetPageSize(LEFTOVER_PAGE_SIZE)!
                .Build()!;
            using ReadRecordsResponse? response = await CallAsync<ReadRecordsResponse>(
                receiver => manager.ReadRecords(request, executor, receiver)).ConfigureAwait(false);
            string[] ids = response is null ? [] : [.. response.Records.Cast<Record>()
                .Where(record => string.Equals(record.Metadata.DataOrigin.PackageName, _context.PackageName, StringComparison.Ordinal))
                .Select(record => record.Metadata.ClientRecordId)
                .OfType<string>()
                .Where(id => id.StartsWith(CLIENT_ID_PREFIX, StringComparison.Ordinal))];
            if (ids.Length == 0)
            {
                return 0;
            }

            RecordIdFilter[] filters = [.. ids.Select(id => RecordIdFilter.FromClientRecordId(recordType, id))];
            try
            {
                _ = await CallAsync<Java.Lang.Object>(receiver => manager.DeleteRecords(filters, executor, receiver)).ConfigureAwait(false);
            }
            finally
            {
                foreach (RecordIdFilter filter in filters)
                {
                    filter.Dispose();
                }
            }

            return ids.Length;
        }
        catch (Exception exception) when (IsCallFailure(exception))
        {
            return -1;
        }
    }

    private static async Task<bool> InsertAsync(HealthConnectManager manager, IExecutor executor, string clientRecordId, int leftovers)
    {
        try
        {
            using HeartRateRecord record = BuildRecord(clientRecordId);
            using InsertRecordsResponse? inserted = await CallAsync<InsertRecordsResponse>(
                receiver => manager.InsertRecords([record], executor, receiver)).ConfigureAwait(false);
            string cleanup = leftovers < 0 ? "failed" : leftovers.ToString(CultureInfo.InvariantCulture);
            SmokeReport.Pass(SmokeChecks.HEALTH_CONNECT_INSERT, $"one synthetic record; earlier records removed={cleanup}");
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

    private static async Task DeleteAsync(HealthConnectManager manager, IExecutor executor, Class recordType, string clientRecordId)
    {
        try
        {
            using RecordIdFilter filter = RecordIdFilter.FromClientRecordId(recordType, clientRecordId);
            _ = await CallAsync<Java.Lang.Object>(receiver => manager.DeleteRecords([filter], executor, receiver)).ConfigureAwait(false);
            IList<Record> remaining = await ReadOwnAsync(manager, executor, recordType, clientRecordId).ConfigureAwait(false);
            if (remaining.Count == 0)
            {
                SmokeReport.Pass(SmokeChecks.HEALTH_CONNECT_DELETE, "synthetic record removed");
                return;
            }

            SmokeReport.Fail(SmokeChecks.HEALTH_CONNECT_DELETE, string.Create(CultureInfo.InvariantCulture, $"records remaining={remaining.Count}"));
        }
        catch (Exception exception) when (IsCallFailure(exception))
        {
            SmokeReport.Fail(SmokeChecks.HEALTH_CONNECT_DELETE, Describe(exception));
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
