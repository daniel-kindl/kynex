using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Health.Connect;
using Kynex.Core.HealthSync;
using Class = Java.Lang.Class;
using Record = Android.Health.Connect.DataTypes.Record;

namespace Kynex.Android.Platform;

/// <summary>
/// The Health Connect port on the framework API of Android 14 and later (decision D1: no binding package). It writes and
/// deletes only the records of Kynex, by client record ID. It reads the exercise sessions of other apps through
/// <see cref="HealthConnectReads"/>, and never changes them. A security error with each permission granted counts as a
/// transient failure, because Android refuses the Health Connect calls of an app in the background.
/// </summary>
/// <param name="context">The application context.</param>
internal sealed class HealthConnectRecordSync(Context context) : IHealthRecordSync
{
    private readonly HealthConnectReads _reads = new(context);

    /// <inheritdoc/>
    public string OwnPackage { get; } = context.PackageName ?? string.Empty;

    /// <inheritdoc/>
    public Task<HealthAccess> GetAccessAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        HealthAccess access = HealthConnectCall.Manager(context) is null
            ? new HealthAccess(IsAvailable: false, Core.HealthSync.HealthPermissions.None)
            : new HealthAccess(IsAvailable: true, HealthConnectPermissions.Granted(context));
        return Task.FromResult(access);
    }

    /// <inheritdoc/>
    public async Task<HealthFailure> UpsertAsync(IReadOnlyList<OwnedHealthRecord> records, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (HealthConnectCall.Manager(context) is not { } manager)
        {
            return HealthFailure.Unavailable;
        }

        List<Record> platform = [];
        try
        {
            platform.AddRange(records.Select(HealthRecordFactory.Build));
            HealthCallResult<InsertRecordsResponse> result = await HealthConnectCall.RunAsync<InsertRecordsResponse>(
                receiver => manager.InsertRecords(platform, context.MainExecutor!, receiver),
                cancellationToken).ConfigureAwait(false);
            result.Value?.Dispose();
            return HealthConnectPermissions.Settle(context, result.Failure, HealthConnectPermissions.Export);
        }
        catch (Java.Lang.IllegalArgumentException)
        {
            // The platform refused to build a record, for example a heart rate value out of its range.
            return HealthFailure.Rejected;
        }
        finally
        {
            foreach (Record record in platform)
            {
                record.Dispose();
            }
        }
    }

    /// <inheritdoc/>
    public async Task<HealthFailure> DeleteAsync(IReadOnlyList<OwnedRecordKey> keys, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (HealthConnectCall.Manager(context) is not { } manager)
        {
            return HealthFailure.Unavailable;
        }

        if (keys.Count == 0)
        {
            return HealthFailure.None;
        }

        List<RecordIdFilter> filters = [];
        try
        {
            foreach (OwnedRecordKey key in keys)
            {
                using Class recordType = HealthRecordFactory.RecordClass(key.Kind);
                filters.Add(RecordIdFilter.FromClientRecordId(recordType, key.ClientRecordId));
            }

            HealthCallResult<Java.Lang.Object> result = await HealthConnectCall.RunAsync<Java.Lang.Object>(
                receiver => manager.DeleteRecords(filters, context.MainExecutor!, receiver),
                cancellationToken).ConfigureAwait(false);
            return HealthConnectPermissions.Settle(context, result.Failure, HealthConnectPermissions.Export);
        }
        finally
        {
            foreach (RecordIdFilter filter in filters)
            {
                filter.Dispose();
            }
        }
    }

    /// <inheritdoc/>
    public Task<HealthChangeToken> GetChangeTokenAsync(CancellationToken cancellationToken)
    {
        return _reads.GetChangeTokenAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public Task<HealthChangesPage> ReadChangesAsync(string token, CancellationToken cancellationToken)
    {
        return _reads.ReadChangesAsync(token, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<HealthSessionsPage> ReadSessionsAsync(DateTimeOffset from, string? pageToken, CancellationToken cancellationToken)
    {
        return _reads.ReadSessionsAsync(from, pageToken, cancellationToken);
    }
}
